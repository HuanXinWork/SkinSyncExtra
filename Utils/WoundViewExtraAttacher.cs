using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SkinSyncExtra
{
    /// <summary>接管并增强 SkinSyncMod.WoundViewAttacher：叠加开关控制、自动头胸剪影、漂移纠偏、左右侧后缀、彩色肌肉与终端主题。</summary>
    internal static class WoundViewExtraAttacher
    {
        private static readonly string[] HeadOuterNames = { "headoutline", "milkheadouter", "headOuterDune" };
        private static readonly string[] HeadInnerNames = { "headMiddle", "milkheadmiddle", "headMiddleDune" };

        private struct ViewAppliedState
        {
            public int BodyId;
            public int CharType;
            public int SkinVersion;
            public string SkinName;
            public bool AutoGenBody;
            public Sprite ExpectedHeadOuter;
            public Sprite ExpectedHeadInner;
        }

        private static readonly Dictionary<int, ViewAppliedState> _appliedByView
            = new Dictionary<int, ViewAppliedState>();
        private static readonly Dictionary<int, float> _origAlphaHitThresholds
            = new Dictionary<int, float>();

        /// <summary>查询指定皮肤是否配置了自定义医疗面板身体图或配色文件（供 Current 页签状态摘要展示）。</summary>
        internal static void DescribeSkinAssets(string skinId, out int spriteCount, out bool hasTheme)
        {
            spriteCount = 0;
            hasTheme = false;
            if (string.IsNullOrEmpty(skinId)) return;
            if (SkinSyncBridge.TryGetWoundSkinData(skinId, out var data) && data.OwnedSprites != null)
            {
                spriteCount = data.OwnedSprites.Count;
            }
            hasTheme = WoundViewConfigLoader.Load(skinId) != null;
        }

        internal static void OnSceneChanged()
        {
            _appliedByView.Clear();
            _origAlphaHitThresholds.Clear();
            SkinAutoArtGenerator.ClearWoundBodyCache(SkinSyncBridge.WoundCustomSprites);
            WoundViewThemeApplier.OnSceneChanged();
        }

        internal static void OnTargetAppliedPrefix(WoundView view)
        {
            if (view != null) _appliedByView.Remove(view.GetInstanceID());
        }

        internal static void OnInvalidatePrefix(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return;
            WoundViewConfigLoader.Invalidate(skinId);
            SkinPaletteExtractor.Invalidate(skinId);
            RestoreViewsBeforeAutoBodyClear();
            SkinAutoArtGenerator.InvalidateWoundBody(skinId, SkinSyncBridge.WoundCustomSprites);
            _appliedByView.Clear();
        }

        internal static void OnClearCachesPrefix()
        {
            WoundViewConfigLoader.Invalidate(null);
            SkinPaletteExtractor.Invalidate(null);
            RestoreAllViewsUnconditionally();
        }

        /// <summary>清缓存或插件卸载前无条件还原所有存活 WoundView（含全局配色开启场景），防销毁染色精灵留下悬空引用。</summary>
        internal static void RestoreAllViewsUnconditionally()
        {
            List<WoundView> views = SkinSyncBridge.WoundCollectActiveViews();
            for (int i = 0; i < views.Count; i++)
            {
                WoundView view = views[i];
                if (view == null) continue;
                ApplyWithData(view, view.body, default, false, null, false, out _, out _);
                WoundViewThemeApplier.ForceRestoreView(view);
            }
        }

        internal static void OnClearCachesPostfix()
        {
            SkinAutoArtGenerator.ClearWoundBodyCache(SkinSyncBridge.WoundCustomSprites);
            WoundViewThemeApplier.ClearCaches();
            _appliedByView.Clear();
            _origAlphaHitThresholds.Clear();
        }

        /// <summary>完整替代 SkinSyncMod.WoundViewAttacher.Apply，在复原原版/应用皮肤贴图的同时叠加自动剪影与终端主题。</summary>
        internal static void Apply(WoundView view, Body bodyOverride)
        {
            if (view == null) return;
            SkinSyncBridge.WoundRegisterActiveView(view);
            Body body = bodyOverride != null ? bodyOverride : view.body;
            int skinVersion = SkinSyncBridge.SkinStateVersion;
            bool enabled = WoundViewThemeApplier.IsFeatureEnabled();
            bool autoBody = enabled && SkinSyncExtraPlugin.Settings != null && SkinSyncExtraPlugin.Settings.AutoGenerateWoundViewBody.Value;
            string skinName = enabled ? SkinSyncBridge.GetActiveSkinForBody(body) : null;

            SkinSyncBridge.WoundSkinDataView data = default;
            bool hasData = !string.IsNullOrEmpty(skinName) && SkinSyncBridge.TryGetWoundSkinData(skinName, out data);

            ApplyWithData(view, body, data, hasData, skinName, autoBody, out Sprite expHeadOut, out Sprite expHeadIn);
            WoundViewThemeApplier.ApplyPanelMeta(view, body, skinName);

            _appliedByView[view.GetInstanceID()] = new ViewAppliedState
            {
                BodyId = body != null ? body.GetInstanceID() : 0,
                CharType = body != null ? body.charType : 0,
                SkinVersion = skinVersion,
                SkinName = skinName ?? string.Empty,
                AutoGenBody = autoBody,
                ExpectedHeadOuter = expHeadOut,
                ExpectedHeadInner = expHeadIn,
            };
        }

        /// <summary>完整替代 SkinSyncMod.WoundViewAttacher.OnUpdateView，增加头部漂移纠偏、每帧物种名/ECG 保活与彩色肌肉保护。</summary>
        internal static void OnUpdateView(WoundView view)
        {
            if (view == null) return;
            SkinSyncBridge.WoundRegisterActiveView(view);
            Body body = view.body;
            int bodyId = body != null ? body.GetInstanceID() : 0;
            int charType = body != null ? body.charType : 0;
            int skinVersion = SkinSyncBridge.SkinStateVersion;
            bool autoBody = WoundViewThemeApplier.IsFeatureEnabled()
                && SkinSyncExtraPlugin.Settings != null && SkinSyncExtraPlugin.Settings.AutoGenerateWoundViewBody.Value;
            int viewId = view.GetInstanceID();

            if (_appliedByView.TryGetValue(viewId, out ViewAppliedState prev)
                && prev.BodyId == bodyId
                && prev.CharType == charType
                && prev.SkinVersion == skinVersion
                && prev.AutoGenBody == autoBody)
            {
                // O(1) 检测 Together 打开面板时将 limbImages[0]（头部）重置回原版 headCharSprites 的情况
                if (HasHeadSpriteDrifted(view, prev))
                {
                    Apply(view, body);
                }
                else
                {
                    WoundViewThemeApplier.MaintainPerFrame(view, body, prev.SkinName);
                }
                ApplyCustomMuscleColors(view);
                return;
            }

            string skinName = WoundViewThemeApplier.IsFeatureEnabled() ? SkinSyncBridge.GetActiveSkinForBody(body) : null;
            if (!_appliedByView.TryGetValue(viewId, out prev)
                || prev.BodyId != bodyId
                || prev.CharType != charType
                || prev.AutoGenBody != autoBody
                || !string.Equals(prev.SkinName, skinName ?? string.Empty, StringComparison.Ordinal))
            {
                Apply(view, body);
            }
            else
            {
                prev.SkinVersion = skinVersion;
                _appliedByView[viewId] = prev;
                if (HasHeadSpriteDrifted(view, prev)) Apply(view, body);
                else WoundViewThemeApplier.MaintainPerFrame(view, body, prev.SkinName);
            }

            ApplyCustomMuscleColors(view);
        }

        internal static void ApplyCustomMuscleColors(WoundView view)
        {
            if (view == null || view.limbImages == null) return;
            if (!WoundViewThemeApplier.IsFeatureEnabled()) return;

            string skinName = _appliedByView.TryGetValue(view.GetInstanceID(), out ViewAppliedState applied)
                ? applied.SkinName
                : SkinSyncBridge.GetActiveSkinForBody(view.body);
            if (string.IsNullOrEmpty(skinName)) return;

            if (SkinSyncBridge.TryGetWoundSkinData(skinName, out var data)
                && data.ColoredSprites != null && data.ColoredSprites.Count > 0)
            {
                WoundViewThemeApplier.ApplyColoredMusclePreservation(
                    view, skinName, SkinSyncBridge.WoundGetMuscleImages(view), data.ColoredSprites);
            }
        }

        internal static void ApplyDynamicLimbImage(WoundView view, Image added, Body limbBody)
        {
            if (view == null || added == null || added.sprite == null || !WoundViewThemeApplier.IsFeatureEnabled()) return;
            SkinSyncBridge.WoundRegisterActiveView(view);
            SkinSyncBridge.WoundPruneDeadImages();

            Body body = limbBody != null ? limbBody : view.body;
            string skinName = SkinSyncBridge.GetActiveSkinForBody(body);
            if (string.IsNullOrEmpty(skinName)) return;
            if (!SkinSyncBridge.TryGetWoundSkinData(skinName, out var data)) return;

            int charType = body != null ? Mathf.Clamp(body.charType, 0, 2) : 0;
            Sprite stock = added.sprite;
            int id = added.GetInstanceID();
            Vector2 stockSize = added.rectTransform.sizeDelta;
            var tracked = SkinSyncBridge.WoundTrackedImages;
            var origImgs = SkinSyncBridge.WoundOrigImageSprites;
            var stockSizes = SkinSyncBridge.WoundStockImageSizes;
            if (tracked != null) tracked[id] = added;
            if (origImgs != null) origImgs[id] = stock;
            if (stockSizes != null) stockSizes[id] = stockSize;

            string side = ResolveSideForImage(view, added);
            if (TryResolveSprite(data, charType, stock.name, side, out Sprite custom))
            {
                added.sprite = custom;
                SkinSyncBridge.WoundFitToStock(added, stockSize, stock, custom, data.BaseSizes);
            }
        }

        private static void RestoreViewsBeforeAutoBodyClear()
        {
            List<WoundView> views = SkinSyncBridge.WoundCollectActiveViews();
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] != null)
                    ApplyWithData(views[i], views[i].body, default, false, null, false, out _, out _);
            }
        }

        private static bool HasHeadSpriteDrifted(WoundView view, ViewAppliedState state)
        {
            if (state.ExpectedHeadOuter == null && state.ExpectedHeadInner == null) return false;
            if (view.limbImages == null || view.limbImages.Length == 0) return false;
            Image headOuter = view.limbImages[0];
            if (headOuter == null) return false;
            if (state.ExpectedHeadOuter != null && headOuter.sprite != state.ExpectedHeadOuter) return true;
            if (state.ExpectedHeadInner != null && headOuter.transform.childCount > 0)
            {
                Image headInner = headOuter.transform.GetChild(0).GetComponent<Image>();
                if (headInner != null && headInner.sprite != state.ExpectedHeadInner) return true;
            }
            return false;
        }

        private static void ApplyWithData(
            WoundView view,
            Body body,
            SkinSyncBridge.WoundSkinDataView data,
            bool hasData,
            string skinName,
            bool allowAutoBody,
            out Sprite appliedHeadOuter,
            out Sprite appliedHeadInner)
        {
            appliedHeadOuter = null;
            appliedHeadInner = null;
            if (view == null) return;
            SkinSyncBridge.WoundPruneDeadImages();

            var customSprites = SkinSyncBridge.WoundCustomSprites;
            var trackedImages = SkinSyncBridge.WoundTrackedImages;
            var origImageSprites = SkinSyncBridge.WoundOrigImageSprites;
            var stockImageSizes = SkinSyncBridge.WoundStockImageSizes;
            var origSrSprites = SkinSyncBridge.WoundOrigSrSprites;
            if (customSprites == null || trackedImages == null || origImageSprites == null || stockImageSizes == null || origSrSprites == null)
                return;

            int charType = body != null ? Mathf.Clamp(body.charType, 0, 2) : 0;

            Image headOuter = view.limbImages != null && view.limbImages.Length > 0 ? view.limbImages[0] : null;
            Image headInner = headOuter != null && headOuter.transform.childCount > 0
                ? headOuter.transform.GetChild(0).GetComponent<Image>()
                : null;
            Image thoraxOuter = view.limbImages != null && view.limbImages.Length > 1 ? view.limbImages[1] : null;
            Image thoraxInner = thoraxOuter != null && thoraxOuter.transform.childCount > 0
                ? thoraxOuter.transform.GetChild(0).GetComponent<Image>()
                : null;

            SkinSyncBridge.WoundTryGetStockHeadSprite(view, charType, false, out Sprite stockHeadOuter);
            SkinSyncBridge.WoundTryGetStockHeadSprite(view, charType, true, out Sprite stockHeadInner);
            Sprite stockThoraxOuter = ResolveStockSpriteSnapshot(thoraxOuter, origImageSprites, customSprites);
            Sprite stockThoraxInner = ResolveStockSpriteSnapshot(thoraxInner, origImageSprites, customSprites);

            SkinAutoArtGenerator.GeneratedWoundBodySet autoSet = null;
            if (allowAutoBody && !string.IsNullOrEmpty(skinName))
            {
                autoSet = SkinAutoArtGenerator.GetOrBuildWoundBody(
                    skinName, charType, stockHeadOuter, stockHeadInner, stockThoraxOuter, stockThoraxInner, customSprites);
            }

            foreach (Image img in view.GetComponentsInChildren<Image>(true))
            {
                if (img == null || img.sprite == null) continue;
                // 跳过终端面板重着色生成的 UI 精灵，避免误记为身体原版基线
                if (img.sprite.name != null && img.sprite.name.EndsWith("_SkinSync", StringComparison.Ordinal)) continue;
                int id = img.GetInstanceID();

                Sprite stockSprite;
                Vector2 stockSize;
                if (img == headOuter && stockHeadOuter != null)
                {
                    stockSprite = stockHeadOuter;
                    stockSize = SkinSyncBridge.WoundComputeNativeUiSize(img, stockSprite);
                    trackedImages[id] = img;
                    origImageSprites[id] = stockSprite;
                    stockImageSizes[id] = stockSize;
                }
                else if (img == headInner && stockHeadInner != null)
                {
                    stockSprite = stockHeadInner;
                    stockSize = SkinSyncBridge.WoundComputeNativeUiSize(img, stockSprite);
                    trackedImages[id] = img;
                    origImageSprites[id] = stockSprite;
                    stockImageSizes[id] = stockSize;
                }
                else
                {
                    if (!customSprites.Contains(img.sprite))
                    {
                        trackedImages[id] = img;
                        origImageSprites[id] = img.sprite;
                        stockImageSizes[id] = img.rectTransform.sizeDelta;
                    }
                    if (!origImageSprites.TryGetValue(id, out stockSprite) || stockSprite == null) continue;
                    if (!stockImageSizes.TryGetValue(id, out stockSize)) stockSize = img.rectTransform.sizeDelta;
                }

                string side = ResolveSideForImage(view, img);
                Sprite custom = null;
                bool useCustom = hasData && TryResolveSprite(data, charType, stockSprite.name, side, out custom);
                if (!useCustom && autoSet != null)
                {
                    useCustom = SkinAutoArtGenerator.TryResolveAutoWoundSprite(autoSet, stockSprite.name, out custom);
                }

                if (useCustom && custom != null)
                {
                    if (img == thoraxOuter && img.sprite != custom && _origAlphaHitThresholds.TryGetValue(id, out float prevOrig))
                    {
                        // 切换胸廓贴图前先在原可读精灵上还原穿透阈值，避免 Unity 在非可读纹理上报错或警告
                        TrySetAlphaHitThreshold(img, prevOrig);
                        _origAlphaHitThresholds.Remove(id);
                    }
                    if (img.sprite != custom) img.sprite = custom;
                    SkinSyncBridge.WoundFitToStock(img, stockSize, stockSprite, custom, hasData ? data.BaseSizes : null);
                    // 仅对 CPU 可读且非 Crunch 压缩的扩边胸廓外框（如自动生成翅膀图）开启像素级透明区点击穿透；
                    // 磁盘自定义图已释放 CPU 副本（isReadable=false），对不可读精灵写 alphaHitTestMinimumThreshold 会直接抛 InvalidOperationException
                    if (img == thoraxOuter && SupportsAlphaHitTest(custom))
                    {
                        if (!_origAlphaHitThresholds.ContainsKey(id))
                        {
                            _origAlphaHitThresholds[id] = img.alphaHitTestMinimumThreshold;
                        }
                        TrySetAlphaHitThreshold(img, 0.2f);
                    }
                    if (img == headOuter) appliedHeadOuter = custom;
                    else if (img == headInner) appliedHeadInner = custom;
                }
                else if (customSprites.Contains(img.sprite))
                {
                    if (img == thoraxOuter && _origAlphaHitThresholds.TryGetValue(id, out float origThreshold))
                    {
                        TrySetAlphaHitThreshold(img, origThreshold);
                        _origAlphaHitThresholds.Remove(id);
                    }
                    img.sprite = stockSprite;
                    img.rectTransform.sizeDelta = stockSize;
                }
            }

            foreach (SpriteRenderer sr in view.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == null || sr.sprite == null) continue;
                int id = sr.GetInstanceID();
                if (!customSprites.Contains(sr.sprite)) origSrSprites[id] = sr.sprite;
                if (!origSrSprites.TryGetValue(id, out Sprite stockSr) || stockSr == null) continue;

                if (hasData && TryResolveSprite(data, charType, stockSr.name, "", out Sprite customSr)) sr.sprite = customSr;
                else if (customSprites.Contains(sr.sprite)) sr.sprite = stockSr;
            }
        }

        internal static bool SupportsAlphaHitTestFormat(bool isReadable, TextureFormat format)
        {
            if (!isReadable) return false;
            return format != TextureFormat.DXT1Crunched
                && format != TextureFormat.DXT5Crunched
                && format != TextureFormat.ETC_RGB4Crunched
                && format != TextureFormat.ETC2_RGBA8Crunched;
        }

        private static bool SupportsAlphaHitTest(Sprite sp)
            => sp != null && sp.texture != null && SupportsAlphaHitTestFormat(sp.texture.isReadable, sp.texture.format);

        private static void TrySetAlphaHitThreshold(Image img, float threshold)
        {
            if (img == null) return;
            if (Mathf.Abs(img.alphaHitTestMinimumThreshold - threshold) <= 0.0001f) return;
            if (img.sprite != null && !SupportsAlphaHitTest(img.sprite)) return;
            try
            {
                img.alphaHitTestMinimumThreshold = threshold;
            }
            catch (Exception ex)
            {
                ExtraLog.Warning($"WoundView: 设置 alphaHitTestMinimumThreshold 失败（已忽略）：{ex.Message}");
            }
        }

        private static Sprite ResolveStockSpriteSnapshot(
            Image img, Dictionary<int, Sprite> origMap, HashSet<Sprite> customSprites)
        {
            if (img == null) return null;
            int id = img.GetInstanceID();
            if (origMap.TryGetValue(id, out Sprite stock) && stock != null) return stock;
            if (img.sprite != null && !customSprites.Contains(img.sprite)) return img.sprite;
            return null;
        }

        private static string ResolveSideForImage(WoundView view, Image img)
        {
            if (view == null || img == null || view.limbImages == null) return "";
            for (int i = 0; i < view.limbImages.Length; i++)
            {
                Image outer = view.limbImages[i];
                if (outer == null) continue;
                if (img == outer || img.transform.IsChildOf(outer.transform))
                {
                    return WoundViewThemeApplier.DetectLimbSideSuffix(outer);
                }
            }
            return "";
        }

        private static bool TryResolveSprite(
            SkinSyncBridge.WoundSkinDataView data, int charType, string stockName, string sideSuffix, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(stockName) || data.Sprites == null || data.SpeciesSprites == null) return false;

            var speciesDict = data.SpeciesSprites[Mathf.Clamp(charType, 0, 2)];
            if (!string.IsNullOrEmpty(sideSuffix))
            {
                string sided = stockName + sideSuffix;
                if (speciesDict != null && speciesDict.TryGetValue(sided, out sprite) && sprite != null) return true;
                if (data.Sprites.TryGetValue(sided, out sprite) && sprite != null) return true;
            }
            if (speciesDict != null && speciesDict.TryGetValue(stockName, out sprite) && sprite != null) return true;
            if (data.Sprites.TryGetValue(stockName, out sprite) && sprite != null) return true;

            if (MatchesAny(stockName, HeadOuterNames))
            {
                return TryLookupFallback(speciesDict, HeadOuterNames, stockName, out sprite)
                    || TryLookupFallback(data.Sprites, HeadOuterNames, stockName, out sprite);
            }
            if (MatchesAny(stockName, HeadInnerNames))
            {
                return TryLookupFallback(speciesDict, HeadInnerNames, stockName, out sprite)
                    || TryLookupFallback(data.Sprites, HeadInnerNames, stockName, out sprite);
            }
            return false;
        }

        private static bool MatchesAny(string name, string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (string.Equals(name, candidates[i], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool TryLookupFallback(Dictionary<string, Sprite> dict, string[] candidates, string skip, out Sprite sprite)
        {
            if (dict != null)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (string.Equals(candidates[i], skip, StringComparison.OrdinalIgnoreCase)) continue;
                    if (dict.TryGetValue(candidates[i], out sprite) && sprite != null) return true;
                }
            }
            sprite = null;
            return false;
        }
    }
}
