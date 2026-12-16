using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinSyncExtra
{
    /// <summary>管理主界面全屏视差立绘（MenuExperimentBlink）与新局选角卡片（PreRunScript）的皮肤替换、原版还原与纹理释放。</summary>
    internal static class MenuPortraitAttacher
    {
        private static readonly string[] PortraitNames = { "portrait.png", "idle.png", "menu.png" };
        private static readonly string[] Blink1Names = { "portrait_blink1.png", "blink1.png" };
        private static readonly string[] Blink2Names = { "portrait_blink2.png", "blink2.png" };
        private static readonly string[] OutlineNames = { "outline.png", "portrait_outline.png" };
        private static readonly string[] ShineNames = { "shine.png", "portrait_shine.png" };
        private static readonly string[] SelectInnerNames = { "select.png", "select_inner.png", "card.png" };
        private static readonly string[] SelectFrameNames = { "select_frame.png", "selectFrame.png", "card_frame.png" };

        private static readonly FieldInfo BlinkChrField = AccessTools.Field(typeof(MenuExperimentBlink), "chr");
        private static readonly FieldInfo PreRunCharNameField = AccessTools.Field(typeof(PreRunScript), "charSelectName");
        private static readonly FieldInfo PreRunCharNotesField = AccessTools.Field(typeof(PreRunScript), "charSelectNotes");
        private static readonly FieldInfo PreRunCharQuirksField = AccessTools.Field(typeof(PreRunScript), "charSelectQuirks");
        private static readonly MethodInfo PreRunUpdateCharTextMethod = AccessTools.Method(typeof(PreRunScript), "UpdateCharacterText");

        private static PropertyInfo _tmpTextProp;
        private static bool _tmpTextPropResolved;

        private sealed class BlinkBaseline
        {
            public Sprite[] OrigSprites;
            public Sprite OrigImageSprite;
            public bool OrigImagePreserveAspect;
            public Vector2 OrigImageAnchoredPos;
            public Vector3 OrigImageLocalScale;
            public Sprite OrigOutlineSprite;
            public bool OrigOutlineEnabled;
            public bool OrigOutlinePreserveAspect;
            public Vector2 OrigOutlineAnchoredPos;
            public Vector3 OrigOutlineLocalScale;
            public Sprite OrigShineSprite;
            public bool OrigShineEnabled;
            public bool OrigShinePreserveAspect;
            public Vector2 OrigShineAnchoredPos;
            public Vector3 OrigShineLocalScale;
            public Vector3 OrigTextLocalPos;
            public bool HasTextPos;
            // 仅当偏移直接写入 anchoredPosition（而非 Parallax.originalPos）时记录，供 MenuParallax.Start 后扣减防双重抵消
            public Vector2 AppliedImageDirectOffset;
            public Vector2 AppliedOutlineDirectOffset;
            public Vector2 AppliedShineDirectOffset;
        }

        private sealed class ImageBaseline
        {
            public Sprite Sprite;
            public bool PreserveAspect;
            public Vector2 AnchoredPos;
            public Vector3 LocalScale;
        }

        private sealed class PreRunBaseline
        {
            public ImageBaseline[] CharImages;
            public ImageBaseline[] CharInnerImages;
        }

        private static readonly Dictionary<int, BlinkBaseline> _blinkBaselines = new Dictionary<int, BlinkBaseline>();
        private static readonly HashSet<int> _blinkStartedIds = new HashSet<int>();
        private static readonly Dictionary<int, PreRunBaseline> _preRunBaselines = new Dictionary<int, PreRunBaseline>();
        private static readonly Dictionary<int, Vector2> _parallaxBasePos = new Dictionary<int, Vector2>();
        private static readonly Dictionary<string, Sprite> _loadedSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, SkinAutoArtGenerator.GeneratedMenuSet> _autoMenuSets = new Dictionary<string, SkinAutoArtGenerator.GeneratedMenuSet>(StringComparer.Ordinal);
        private static readonly Dictionary<string, SkinAutoArtGenerator.GeneratedSelectPair> _autoSelectPairs = new Dictionary<string, SkinAutoArtGenerator.GeneratedSelectPair>(StringComparer.Ordinal);
        private static readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private static readonly List<Sprite> _ownedSprites = new List<Sprite>();
        private static Sprite _transparentSprite;

        internal static bool IsFeatureEnabled()
        {
            var cfg = SkinSyncExtraPlugin.Settings;
            if (cfg == null) return false;
            return cfg.ReplaceMenuPortrait.Value && !SkinSyncBridge.VanillaSkinForSelfValue;
        }

        internal static void OnBlinkStarted(MenuExperimentBlink blink)
        {
            if (blink == null) return;
            _blinkStartedIds.Add(blink.GetInstanceID());
            EnsureBlinkBaseline(blink);
            ApplyToBlink(blink, ResolveActiveMenuSkin());
        }

        internal static void OnParallaxStarted(MenuParallax parallax)
        {
            if (parallax == null || parallax.parallax == null || parallax.parallax.layers == null) return;
            // MenuParallax.Start 刚将各层 originalPos 重写为实际 anchoredPosition，覆盖刷新基线以取代 Start 前的默认值
            CaptureParallaxBaselines(parallax, overwrite: true);

            var blink = UnityEngine.Object.FindObjectOfType<MenuExperimentBlink>();
            // 仅当 MenuExperimentBlink.Start 已完成时才同步偏移，避免抢跑快照未按 lastchar 初始化的 sprites
            if (blink != null && _blinkStartedIds.Contains(blink.GetInstanceID()))
            {
                CorrectParallaxBaselineForBlink(blink);
                ApplyToBlink(blink, ResolveActiveMenuSkin());
            }
        }

        internal static void OnPreRunStarted(PreRunScript pre)
        {
            if (pre == null) return;
            EnsurePreRunBaseline(pre);
            string skinId = ResolveActiveMenuSkin();
            ApplyToPreRunImages(pre, skinId);
            ApplyCharacterSelectText(pre, skinId);
        }

        internal static void OnCharacterSelected(PreRunScript pre)
        {
            if (pre == null) return;
            ApplyCharacterSelectText(pre, ResolveActiveMenuSkin());
        }

        internal static void OnUpdateCharacterTextPostfix(PreRunScript pre)
        {
            if (pre == null) return;
            ApplyCharacterSelectText(pre, ResolveActiveMenuSkin());
        }

        /// <summary>切换皮肤、F8 重扫或改动视觉开关时立即刷新主界面立绘与选角文本。</summary>
        internal static void RefreshCurrentScene(bool clearCaches = false)
        {
            if (clearCaches)
            {
                MenuPortraitConfigLoader.Invalidate(null);
                SkinPaletteExtractor.Invalidate(null);
            }

            var blink = UnityEngine.Object.FindObjectOfType<MenuExperimentBlink>();
            var pre = UnityEngine.Object.FindObjectOfType<PreRunScript>();

            // 先还原原版引用，避免释放旧 Sprite/Texture 时界面组件悬空引用已销毁贴图
            if (blink != null) RestoreBlink(blink);
            if (pre != null) RestorePreRunImages(pre);

            if (clearCaches)
            {
                DestroyOwnedAssets();
            }

            if (blink == null && pre == null) return;

            string skinId = ResolveActiveMenuSkin();
            if (blink != null) ApplyToBlink(blink, skinId);
            if (pre != null)
            {
                ApplyToPreRunImages(pre, skinId);
                RefreshPreRunCharacterText(pre);
            }
        }

        /// <summary>离开 PreGen 场景或退出游戏时释放全部主界面动态纹理与快照引用。</summary>
        internal static void DisposeSceneResources()
        {
            var blink = UnityEngine.Object.FindObjectOfType<MenuExperimentBlink>();
            if (blink != null) RestoreBlink(blink);
            var pre = UnityEngine.Object.FindObjectOfType<PreRunScript>();
            if (pre != null) RestorePreRunImages(pre);

            _blinkBaselines.Clear();
            _blinkStartedIds.Clear();
            _preRunBaselines.Clear();
            _parallaxBasePos.Clear();
            DestroyOwnedAssets();
        }

        private static string ResolveActiveMenuSkin()
        {
            if (!IsFeatureEnabled()) return "";
            string cur = SkinSyncBridge.CurrentSkinValue;
            if (string.IsNullOrEmpty(cur)) return "";
            if (!string.IsNullOrEmpty(MenuPortraitConfigLoader.GetMenuDir(cur))) return cur;
            var cfg = SkinSyncExtraPlugin.Settings;
            if (cfg != null && (cfg.AutoGenerateMenuPortrait.Value || cfg.AutoGenerateSelectPortraits.Value))
            {
                return cur;
            }
            return "";
        }

        private static bool IsAutoMenuPortraitEnabled()
            => SkinSyncExtraPlugin.Settings != null && SkinSyncExtraPlugin.Settings.AutoGenerateMenuPortrait.Value;

        private static bool IsAutoSelectPortraitsEnabled()
            => SkinSyncExtraPlugin.Settings != null && SkinSyncExtraPlugin.Settings.AutoGenerateSelectPortraits.Value;

        private static int ReadBlinkCharType(MenuExperimentBlink blink)
        {
            try
            {
                if (BlinkChrField != null && BlinkChrField.GetValue(blink) is int v)
                    return Mathf.Clamp(v, 0, 2);
            }
            catch { }
            return Mathf.Clamp(PlayerPrefs.GetInt("lastchar"), 0, 2);
        }

        private static BlinkBaseline EnsureBlinkBaseline(MenuExperimentBlink blink)
        {
            int id = blink.GetInstanceID();
            if (_blinkBaselines.TryGetValue(id, out var existing)) return existing;

            var img = blink.GetComponent<Image>();
            var b = new BlinkBaseline
            {
                OrigSprites = blink.sprites != null ? (Sprite[])blink.sprites.Clone() : null,
                OrigImageSprite = img != null ? img.sprite : null,
                OrigImagePreserveAspect = img != null && img.preserveAspect,
                OrigImageAnchoredPos = img != null ? img.rectTransform.anchoredPosition : Vector2.zero,
                OrigImageLocalScale = img != null ? img.rectTransform.localScale : Vector3.one,
                OrigOutlineSprite = blink.outline != null ? blink.outline.sprite : null,
                OrigOutlineEnabled = blink.outline != null && blink.outline.enabled,
                OrigOutlinePreserveAspect = blink.outline != null && blink.outline.preserveAspect,
                OrigOutlineAnchoredPos = blink.outline != null ? blink.outline.rectTransform.anchoredPosition : Vector2.zero,
                OrigOutlineLocalScale = blink.outline != null ? blink.outline.rectTransform.localScale : Vector3.one,
                OrigShineSprite = blink.shine != null ? blink.shine.sprite : null,
                OrigShineEnabled = blink.shine != null && blink.shine.enabled,
                OrigShinePreserveAspect = blink.shine != null && blink.shine.preserveAspect,
                OrigShineAnchoredPos = blink.shine != null ? blink.shine.rectTransform.anchoredPosition : Vector2.zero,
                OrigShineLocalScale = blink.shine != null ? blink.shine.rectTransform.localScale : Vector3.one,
                HasTextPos = blink.text != null,
                OrigTextLocalPos = blink.text != null ? blink.text.localPosition : Vector3.zero,
            };
            _blinkBaselines[id] = b;
            return b;
        }

        private static PreRunBaseline EnsurePreRunBaseline(PreRunScript pre)
        {
            int id = pre.GetInstanceID();
            if (_preRunBaselines.TryGetValue(id, out var existing)) return existing;

            var b = new PreRunBaseline
            {
                CharImages = SnapshotImages(pre.charImages),
                CharInnerImages = SnapshotImages(pre.charInnerImages),
            };
            _preRunBaselines[id] = b;
            return b;
        }

        private static ImageBaseline[] SnapshotImages(List<Image> list)
        {
            if (list == null) return Array.Empty<ImageBaseline>();
            var arr = new ImageBaseline[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var img = list[i];
                arr[i] = img != null
                    ? new ImageBaseline
                    {
                        Sprite = img.sprite,
                        PreserveAspect = img.preserveAspect,
                        AnchoredPos = img.rectTransform.anchoredPosition,
                        LocalScale = img.rectTransform.localScale,
                    }
                    : new ImageBaseline();
            }
            return arr;
        }

        private static bool ApplyToBlink(MenuExperimentBlink blink, string skinId)
        {
            var baseline = EnsureBlinkBaseline(blink);
            RestoreBlink(blink);
            if (string.IsNullOrEmpty(skinId)) return false;

            int chr = ReadBlinkCharType(blink);
            string menuDir = MenuPortraitConfigLoader.GetMenuDir(skinId);
            var cfg = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.Load(skinId) : null;
            var resolved = MenuPortraitConfigLoader.Resolve(cfg, chr, Locale.currentLangName);

            string portraitPath = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindTextureFile(menuDir, chr, PortraitNames) : null;
            string blink1Path = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindTextureFile(menuDir, chr, Blink1Names) : null;
            string blink2Path = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindTextureFile(menuDir, chr, Blink2Names) : null;
            string outlinePath = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindTextureFile(menuDir, chr, OutlineNames) : null;
            string shinePath = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindTextureFile(menuDir, chr, ShineNames) : null;

            Sprite sp0 = LoadMenuSprite(portraitPath, resolved.PointFilter);
            Sprite sp1 = LoadMenuSprite(blink1Path, resolved.PointFilter) ?? sp0;
            Sprite sp2 = LoadMenuSprite(blink2Path, resolved.PointFilter) ?? sp1;
            Sprite spOutline = LoadMenuSprite(outlinePath, resolved.PointFilter);
            Sprite spShine = LoadMenuSprite(shinePath, resolved.PointFilter);

            bool usedCustomPortrait = sp0 != null;
            bool usedAutoPortrait = false;

            if (!usedCustomPortrait && IsAutoMenuPortraitEnabled())
            {
                var autoSet = GetOrBuildAutoMenuSet(skinId, chr);
                if (autoSet != null && autoSet.Frame0 != null)
                {
                    sp0 = autoSet.Frame0;
                    sp1 = autoSet.Frame1 ?? sp0;
                    sp2 = autoSet.Frame2 ?? sp1;
                    if (spOutline == null) spOutline = autoSet.Outline;
                    usedAutoPortrait = true;
                }
            }

            bool changed = false;
            bool portraitTransformApplied = false;
            var img = blink.GetComponent<Image>();
            var offset = new Vector2(resolved.PortraitOffsetX, resolved.PortraitOffsetY);
            bool outlineIsChild = img != null && blink.outline != null && blink.outline.transform.IsChildOf(img.transform);
            bool shineIsChild = img != null && blink.shine != null && blink.shine.transform.IsChildOf(img.transform);

            if (sp0 != null && img != null)
            {
                if (blink.sprites != null && blink.sprites.Length >= 3)
                {
                    blink.sprites[0] = sp0;
                    blink.sprites[1] = sp1;
                    blink.sprites[2] = sp2;
                }
                img.sprite = sp0;
                if (usedCustomPortrait)
                {
                    img.preserveAspect = resolved.PreserveAspect;
                    img.rectTransform.localScale = baseline.OrigImageLocalScale * resolved.PortraitScale;
                    bool wroteDirect = ApplyLayerOffset(img.rectTransform, baseline.OrigImageAnchoredPos, offset);
                    baseline.AppliedImageDirectOffset = wroteDirect ? offset : Vector2.zero;
                    portraitTransformApplied = true;
                }
                else
                {
                    img.preserveAspect = false;
                }
                changed = true;
            }

            if (blink.outline != null)
            {
                if (spOutline != null)
                {
                    blink.outline.sprite = spOutline;
                    blink.outline.enabled = true;
                    if (usedCustomPortrait)
                    {
                        blink.outline.preserveAspect = resolved.PreserveAspect;
                        // level0 中 Overlay 是 Experiment 的直接子节点，父节点已承载缩放与偏移，子节点不可重复叠加
                        if (ShouldApplyIndependentLayerTransform(outlineIsChild, portraitTransformApplied))
                        {
                            blink.outline.rectTransform.localScale = baseline.OrigOutlineLocalScale * resolved.PortraitScale;
                            bool wroteDirect = ApplyLayerOffset(blink.outline.rectTransform, baseline.OrigOutlineAnchoredPos, offset);
                            baseline.AppliedOutlineDirectOffset = wroteDirect ? offset : Vector2.zero;
                        }
                    }
                    else
                    {
                        blink.outline.preserveAspect = false;
                    }
                    changed = true;
                }
                else if (usedCustomPortrait && resolved.HideOriginalOutline)
                {
                    blink.outline.enabled = false;
                }
            }

            if (blink.shine != null)
            {
                if (spShine != null)
                {
                    blink.shine.sprite = spShine;
                    blink.shine.enabled = true;
                    blink.shine.preserveAspect = resolved.PreserveAspect;
                    if (ShouldApplyIndependentLayerTransform(shineIsChild, portraitTransformApplied))
                    {
                        blink.shine.rectTransform.localScale = baseline.OrigShineLocalScale * resolved.PortraitScale;
                        bool wroteDirect = ApplyLayerOffset(blink.shine.rectTransform, baseline.OrigShineAnchoredPos, offset);
                        baseline.AppliedShineDirectOffset = wroteDirect ? offset : Vector2.zero;
                    }
                    changed = true;
                }
                else if ((usedCustomPortrait && resolved.HideOriginalShine) || usedAutoPortrait)
                {
                    blink.shine.enabled = false;
                }
            }

            if (blink.text != null && (Mathf.Abs(resolved.TitleOffsetX) > 0.01f || Mathf.Abs(resolved.TitleOffsetY) > 0.01f))
            {
                blink.text.localPosition = baseline.OrigTextLocalPos + new Vector3(resolved.TitleOffsetX, resolved.TitleOffsetY, 0f);
                changed = true;
            }

            if (changed)
            {
                ExtraLog.Debug($"MenuPortrait: 已替换主标题立绘 ({skinId}, chr={chr}, mode={(usedAutoPortrait ? "auto" : "custom")})");
            }
            return changed;
        }

        private static void RestoreBlink(MenuExperimentBlink blink)
        {
            if (blink == null || !_blinkBaselines.TryGetValue(blink.GetInstanceID(), out var b)) return;

            var img = blink.GetComponent<Image>();
            if (b.OrigSprites != null && blink.sprites != null)
            {
                int n = Mathf.Min(b.OrigSprites.Length, blink.sprites.Length);
                for (int i = 0; i < n; i++) blink.sprites[i] = b.OrigSprites[i];
            }
            if (img != null)
            {
                img.sprite = b.OrigImageSprite;
                img.preserveAspect = b.OrigImagePreserveAspect;
                img.rectTransform.localScale = b.OrigImageLocalScale;
                RestoreLayerOffset(img.rectTransform, b.OrigImageAnchoredPos);
            }
            if (blink.outline != null)
            {
                blink.outline.sprite = b.OrigOutlineSprite;
                blink.outline.enabled = b.OrigOutlineEnabled;
                blink.outline.preserveAspect = b.OrigOutlinePreserveAspect;
                blink.outline.rectTransform.localScale = b.OrigOutlineLocalScale;
                RestoreLayerOffset(blink.outline.rectTransform, b.OrigOutlineAnchoredPos);
            }
            if (blink.shine != null)
            {
                blink.shine.sprite = b.OrigShineSprite;
                blink.shine.enabled = b.OrigShineEnabled;
                blink.shine.preserveAspect = b.OrigShinePreserveAspect;
                blink.shine.rectTransform.localScale = b.OrigShineLocalScale;
                RestoreLayerOffset(blink.shine.rectTransform, b.OrigShineAnchoredPos);
            }
            if (blink.text != null && b.HasTextPos)
            {
                blink.text.localPosition = b.OrigTextLocalPos;
            }
            b.AppliedImageDirectOffset = Vector2.zero;
            b.AppliedOutlineDirectOffset = Vector2.zero;
            b.AppliedShineDirectOffset = Vector2.zero;
        }

        private static bool ApplyToPreRunImages(PreRunScript pre, string skinId)
        {
            var baseline = EnsurePreRunBaseline(pre);
            RestorePreRunImages(pre);
            if (string.IsNullOrEmpty(skinId)) return false;

            string menuDir = MenuPortraitConfigLoader.GetMenuDir(skinId);
            var cfg = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.Load(skinId) : null;
            string rootSelect = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindRootOnlyTextureFile(menuDir, SelectInnerNames) : null;
            string rootFrame = !string.IsNullOrEmpty(menuDir) ? MenuPortraitConfigLoader.FindRootOnlyTextureFile(menuDir, SelectFrameNames) : null;
            bool allowAutoSelect = IsAutoSelectPortraitsEnabled();

            bool changed = false;
            int count = Mathf.Max(
                pre.charInnerImages != null ? pre.charInnerImages.Count : 0,
                pre.charImages != null ? pre.charImages.Count : 0);

            for (int i = 0; i < count; i++)
            {
                var resolved = MenuPortraitConfigLoader.Resolve(cfg, i, Locale.currentLangName);
                string spInnerPath = !string.IsNullOrEmpty(menuDir)
                    ? (MenuPortraitConfigLoader.FindSpeciesOnlyTextureFile(menuDir, i, SelectInnerNames) ?? rootSelect)
                    : null;
                string spFramePath = !string.IsNullOrEmpty(menuDir)
                    ? (MenuPortraitConfigLoader.FindSpeciesOnlyTextureFile(menuDir, i, SelectFrameNames) ?? rootFrame)
                    : null;

                bool customInnerReplaced = false;
                bool customFrameReplaced = false;
                SkinAutoArtGenerator.GeneratedSelectPair autoPair = null;
                var innerImg = pre.charInnerImages != null && i < pre.charInnerImages.Count ? pre.charInnerImages[i] : null;
                var frameImg = pre.charImages != null && i < pre.charImages.Count ? pre.charImages[i] : null;
                var innerBaseRec = baseline.CharInnerImages != null && i < baseline.CharInnerImages.Length ? baseline.CharInnerImages[i] : null;
                var frameBaseRec = baseline.CharImages != null && i < baseline.CharImages.Length ? baseline.CharImages[i] : null;
                bool innerIsChildOfFrame = innerImg != null && frameImg != null && innerImg.transform.IsChildOf(frameImg.transform);

                if (innerImg != null)
                {
                    if (!string.IsNullOrEmpty(spInnerPath))
                    {
                        var sp = LoadMenuSprite(spInnerPath, resolved.PointFilter);
                        if (sp != null)
                        {
                            innerImg.sprite = sp;
                            innerImg.preserveAspect = resolved.SelectPreserveAspect;
                            customInnerReplaced = true;
                            changed = true;
                        }
                    }
                    else if (allowAutoSelect)
                    {
                        autoPair = GetOrBuildAutoSelectPair(skinId, i);
                        if (autoPair != null && autoPair.Inner != null)
                        {
                            innerImg.sprite = autoPair.Inner;
                            innerImg.preserveAspect = true;
                            changed = true;
                        }
                    }
                }

                if (frameImg != null)
                {
                    if (!string.IsNullOrEmpty(spFramePath))
                    {
                        var sp = LoadMenuSprite(spFramePath, resolved.PointFilter);
                        if (sp != null)
                        {
                            frameImg.sprite = sp;
                            frameImg.preserveAspect = resolved.SelectPreserveAspect;
                            customFrameReplaced = true;
                            changed = true;
                        }
                    }
                    else if (customInnerReplaced && resolved.HideOriginalSelectFrame)
                    {
                        frameImg.sprite = GetOrCreateTransparentSprite();
                        changed = true;
                    }
                    else if (autoPair != null && autoPair.Frame != null)
                    {
                        frameImg.sprite = autoPair.Frame;
                        frameImg.preserveAspect = true;
                        changed = true;
                    }
                }

                var selectOffset = new Vector2(resolved.SelectOffsetX, resolved.SelectOffsetY);
                if (innerIsChildOfFrame)
                {
                    // level0 中选角内图 Char*(1) 是白框 Char* 的子节点，仅对父节点应用一次缩放与偏移防止内图二次放大/错位
                    if ((customInnerReplaced || customFrameReplaced) && frameBaseRec != null)
                    {
                        frameImg.rectTransform.localScale = frameBaseRec.LocalScale * resolved.SelectScale;
                        frameImg.rectTransform.anchoredPosition = frameBaseRec.AnchoredPos + selectOffset;
                    }
                }
                else
                {
                    if (customInnerReplaced && innerImg != null && innerBaseRec != null)
                    {
                        innerImg.rectTransform.localScale = innerBaseRec.LocalScale * resolved.SelectScale;
                        innerImg.rectTransform.anchoredPosition = innerBaseRec.AnchoredPos + selectOffset;
                    }
                    if (customFrameReplaced && frameImg != null && frameBaseRec != null)
                    {
                        frameImg.rectTransform.localScale = frameBaseRec.LocalScale * resolved.SelectScale;
                        frameImg.rectTransform.anchoredPosition = frameBaseRec.AnchoredPos + selectOffset;
                    }
                }
            }

            if (changed) ExtraLog.Debug($"MenuPortrait: 已替换选角界面立绘 ({skinId})");
            return changed;
        }

        private static void RestorePreRunImages(PreRunScript pre)
        {
            if (pre == null || !_preRunBaselines.TryGetValue(pre.GetInstanceID(), out var b)) return;
            RestoreImageList(pre.charImages, b.CharImages);
            RestoreImageList(pre.charInnerImages, b.CharInnerImages);
        }

        private static void RestoreImageList(List<Image> list, ImageBaseline[] baselines)
        {
            if (list == null || baselines == null) return;
            int n = Mathf.Min(list.Count, baselines.Length);
            for (int i = 0; i < n; i++)
            {
                if (list[i] == null || baselines[i] == null) continue;
                list[i].sprite = baselines[i].Sprite;
                list[i].preserveAspect = baselines[i].PreserveAspect;
                list[i].rectTransform.anchoredPosition = baselines[i].AnchoredPos;
                list[i].rectTransform.localScale = baselines[i].LocalScale;
            }
        }

        private static void RefreshPreRunCharacterText(PreRunScript pre)
        {
            if (pre == null) return;
            try { PreRunUpdateCharTextMethod?.Invoke(pre, null); }
            catch (Exception ex) { ExtraLog.Warning("MenuPortrait: 刷新选角角色文案失败：" + ex.Message); }
        }

        private static void ApplyCharacterSelectText(PreRunScript pre, string skinId)
        {
            if (pre == null || string.IsNullOrEmpty(skinId)) return;
            var cfg = MenuPortraitConfigLoader.Load(skinId);
            if (cfg == null) return;

            int chr = Mathf.Clamp(PreRunScript.characterSelected, 0, 2);
            var resolved = MenuPortraitConfigLoader.Resolve(cfg, chr, Locale.currentLangName);
            if (!string.IsNullOrEmpty(resolved.SelectName)) TrySetTmpText(PreRunCharNameField?.GetValue(pre), resolved.SelectName);
            if (!string.IsNullOrEmpty(resolved.SelectDesc)) TrySetTmpText(PreRunCharNotesField?.GetValue(pre), resolved.SelectDesc);
            if (!string.IsNullOrEmpty(resolved.SelectQuirks)) TrySetTmpText(PreRunCharQuirksField?.GetValue(pre), resolved.SelectQuirks);
        }

        internal static bool ShouldApplyIndependentLayerTransform(bool isChildOfPrimary, bool primaryTransformApplied)
            => !isChildOfPrimary || !primaryTransformApplied;

        internal static Vector2 ComputeCorrectedParallaxBase(Vector2 parallaxCapturedPos, Vector2 appliedDirectOffset)
            => parallaxCapturedPos - appliedDirectOffset;

        private static void CaptureParallaxBaselines(MenuParallax parallax, bool overwrite = false)
        {
            var layers = parallax.parallax.layers;
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                if (layer == null || layer.reference == null) continue;
                int id = layer.reference.GetInstanceID();
                if (overwrite || !_parallaxBasePos.ContainsKey(id)) _parallaxBasePos[id] = layer.originalPos;
            }
        }

        private static void CorrectParallaxBaselineForBlink(MenuExperimentBlink blink)
        {
            if (blink == null || !_blinkBaselines.TryGetValue(blink.GetInstanceID(), out var b)) return;
            var img = blink.GetComponent<Image>();
            SubtractAppliedOffset(img != null ? img.rectTransform : null, b.AppliedImageDirectOffset);
            SubtractAppliedOffset(blink.outline != null ? blink.outline.rectTransform : null, b.AppliedOutlineDirectOffset);
            SubtractAppliedOffset(blink.shine != null ? blink.shine.rectTransform : null, b.AppliedShineDirectOffset);
        }

        private static void SubtractAppliedOffset(RectTransform rt, Vector2 appliedDirectOffset)
        {
            if (rt == null || appliedDirectOffset == Vector2.zero) return;
            int id = rt.GetInstanceID();
            if (_parallaxBasePos.TryGetValue(id, out var recorded))
            {
                _parallaxBasePos[id] = ComputeCorrectedParallaxBase(recorded, appliedDirectOffset);
            }
        }

        /// <summary>应用图层偏移；若直接改写了 anchoredPosition（未命中 Parallax 层）则返回 true，供视差启动后修正基线。</summary>
        private static bool ApplyLayerOffset(RectTransform rt, Vector2 fallbackOrigin, Vector2 offset)
        {
            if (rt == null) return false;
            var parallax = MenuParallax.instance;
            if (parallax != null && parallax.parallax != null && parallax.parallax.layers != null)
            {
                CaptureParallaxBaselines(parallax);
                var layers = parallax.parallax.layers;
                for (int i = 0; i < layers.Count; i++)
                {
                    var layer = layers[i];
                    if (layer == null || layer.reference != rt) continue;
                    int id = rt.GetInstanceID();
                    Vector2 basePos = _parallaxBasePos.TryGetValue(id, out var cached) ? cached : layer.originalPos;
                    _parallaxBasePos[id] = basePos;
                    layer.originalPos = basePos + offset;
                    return false;
                }
            }
            rt.anchoredPosition = fallbackOrigin + offset;
            return true;
        }

        private static void RestoreLayerOffset(RectTransform rt, Vector2? fallbackOrigin)
        {
            if (rt == null) return;
            int id = rt.GetInstanceID();
            var parallax = MenuParallax.instance;
            if (parallax != null && parallax.parallax != null && parallax.parallax.layers != null
                && _parallaxBasePos.TryGetValue(id, out var basePos))
            {
                var layers = parallax.parallax.layers;
                for (int i = 0; i < layers.Count; i++)
                {
                    var layer = layers[i];
                    if (layer == null || layer.reference != rt) continue;
                    layer.originalPos = basePos;
                    return;
                }
            }
            if (fallbackOrigin.HasValue) rt.anchoredPosition = fallbackOrigin.Value;
        }

        private static Sprite LoadMenuSprite(string filePath, bool? pointFilter)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            string cacheKey = filePath + "|" + (pointFilter.HasValue ? (pointFilter.Value ? "P" : "B") : "A");
            if (_loadedSprites.TryGetValue(cacheKey, out var cached) && cached != null) return cached;

            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                if (!SkinSyncBridge.IsPngDimensionsSafe(bytes, filePath)) return null;

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: true))
                {
                    UnityEngine.Object.Destroy(tex);
                    return null;
                }

                bool usePoint = pointFilter ?? (Mathf.Max(tex.width, tex.height) <= 480);
                tex.filterMode = usePoint ? FilterMode.Point : FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;

                var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                _ownedTextures.Add(tex);
                _ownedSprites.Add(sp);
                _loadedSprites[cacheKey] = sp;
                return sp;
            }
            catch (Exception ex)
            {
                ExtraLog.Warning($"MenuPortrait: 加载立绘贴图失败 ({filePath})：{ex.Message}");
                return null;
            }
        }

        private static SkinAutoArtGenerator.GeneratedMenuSet GetOrBuildAutoMenuSet(string skinId, int charType)
        {
            string key = skinId + "|" + charType;
            if (_autoMenuSets.TryGetValue(key, out var cached)) return cached;

            var built = SkinAutoArtGenerator.GenerateAssembledMenuSet(skinId, charType);
            _autoMenuSets[key] = built;
            if (built != null)
            {
                _ownedSprites.AddRange(built.OwnedSprites);
                _ownedTextures.AddRange(built.OwnedTextures);
            }
            return built;
        }

        private static SkinAutoArtGenerator.GeneratedSelectPair GetOrBuildAutoSelectPair(string skinId, int charType)
        {
            string key = skinId + "|" + charType;
            if (_autoSelectPairs.TryGetValue(key, out var cached)) return cached;

            var built = SkinAutoArtGenerator.GenerateAssembledSelectPair(skinId, charType);
            _autoSelectPairs[key] = built;
            if (built != null)
            {
                _ownedSprites.AddRange(built.OwnedSprites);
                _ownedTextures.AddRange(built.OwnedTextures);
            }
            return built;
        }

        private static Sprite GetOrCreateTransparentSprite()
        {
            if (_transparentSprite != null) return _transparentSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.SetPixels32(new Color32[16]);
            tex.Apply(false, makeNoLongerReadable: true);
            _transparentSprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _ownedTextures.Add(tex);
            _ownedSprites.Add(_transparentSprite);
            return _transparentSprite;
        }

        private static void DestroyOwnedAssets()
        {
            _loadedSprites.Clear();
            _autoMenuSets.Clear();
            _autoSelectPairs.Clear();
            _transparentSprite = null;
            for (int i = 0; i < _ownedSprites.Count; i++)
            {
                if (_ownedSprites[i] != null) UnityEngine.Object.Destroy(_ownedSprites[i]);
            }
            _ownedSprites.Clear();
            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                if (_ownedTextures[i] != null) UnityEngine.Object.Destroy(_ownedTextures[i]);
            }
            _ownedTextures.Clear();
        }

        private static void TrySetTmpText(object tmpComponent, string value)
        {
            if (tmpComponent == null) return;
            if (!_tmpTextPropResolved)
            {
                _tmpTextPropResolved = true;
                _tmpTextProp = tmpComponent.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
            }
            if (_tmpTextProp == null || !_tmpTextProp.CanWrite) return;
            try { _tmpTextProp.SetValue(tmpComponent, value, null); }
            catch { }
        }
    }
}
