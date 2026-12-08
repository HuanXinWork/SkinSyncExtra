using System;
using BepInEx;
using HarmonyLib;
using SkinSyncExtra.Patches;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>SkinSync 独立扩展模组入口：硬依赖 SkinSync &gt;= v1.2.10，负责立绘自动组装、医疗面板增强与调色盘、角色台词配置与联机同步扩展。</summary>
    [BepInPlugin(PluginGuid, "SkinSync Extra", BuildInfo.Version)]
    [BepInDependency(SkinSyncBridge.SkinSyncGuid, "1.2.10")]
    public sealed class SkinSyncExtraPlugin : BaseUnityPlugin
    {
        internal const string PluginGuid = "com.huanxin.skinsync.extra";

        internal static ExtraSettings Settings { get; private set; }
        internal static Harmony HarmonyInstance { get; private set; }

        private static bool _coreSettingsSubscribed;
        private static bool _disposed;
        private static EventHandler _onVanillaSelfChanged;
        private static EventHandler _onVanillaOthersChanged;
        private static EventHandler _onPreferredLangChanged;

        private void Awake()
        {
            // 与 SkinSync 主插件保持一致，防止切换场景时 BepInEx 共享宿主被销毁导致事件/协程失效
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(gameObject);

            ExtraLog.Init(Logger);
            Settings = new ExtraSettings(Config);

            if (!SkinSyncBridge.Initialize())
            {
                ExtraLog.Error("SkinSyncExtra 初始化中止：SkinSync 目标契约不完整，请检查 SkinSync 版本（需 >= v1.2.10）。");
                return;
            }

            BindExtraSettingEvents();
            TryBindCoreSettingEvents();

            HarmonyInstance = new Harmony(PluginGuid);
            RegisterPatches();

            // 补丁安装完成后清理一次路径缓存，确保仅含 Menu/ 或 WoundView/ 的皮肤目录也能被正确识别
            SkinSyncBridge.InvalidateSkinPath(null);
            ExtraLog.Info($"SkinSync Extra v{BuildInfo.Version} loaded.");
        }

        private void Update()
        {
            if (_disposed) return;
            ExtraUiController.TickStaleEmbeddedPalettes();
        }

        private void OnDestroy()
        {
            DisposeAllResources();
        }

        internal static void DisposeAllResources()
        {
            if (_disposed) return;
            _disposed = true;

            try { UnbindCoreSettingEvents(); } catch { }
            try { DialogueResolver.RestoreAllTalkerColors(); } catch { }
            try
            {
                WoundViewExtraAttacher.RestoreAllViewsUnconditionally();
                WoundViewExtraAttacher.OnClearCachesPostfix();
            }
            catch { }
            try { MenuPortraitAttacher.DisposeSceneResources(); } catch { }
            try { ExtraUiController.DisposeAll(); } catch { }
            try
            {
                HarmonyInstance?.UnpatchSelf();
                HarmonyInstance = null;
            }
            catch { }
        }

        private static void BindExtraSettingEvents()
        {
            Settings.ReplaceMenuPortrait.SettingChanged += (_, __) => MenuPortraitAttacher.RefreshCurrentScene(clearCaches: false);
            Settings.AutoGenerateMenuPortrait.SettingChanged += (_, __) => MenuPortraitAttacher.RefreshCurrentScene(clearCaches: false);
            Settings.AutoGenerateSelectPortraits.SettingChanged += (_, __) => MenuPortraitAttacher.RefreshCurrentScene(clearCaches: false);
            Settings.ReplaceCharacterDialogue.SettingChanged += (_, __) => DialogueResolver.InvalidateAndRefresh(clearConfigCache: false);
            Settings.ReplaceWoundView.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.AutoGenerateWoundViewBody.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.WoundPanelColorEnabled.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.WoundPanelBgColor.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.WoundPanelAccentColor.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.WoundPanelTextColor.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
            Settings.WoundPanelCritTextColor.SettingChanged += (_, __) => SkinSyncBridge.WoundViewRefreshAll();
        }

        /// <summary>订阅 SkinSync 核心配置变化事件（由于 HardDependency 保证 SkinSync.Awake 先行执行，通常立即可绑定）。</summary>
        internal static void TryBindCoreSettingEvents()
        {
            if (_coreSettingsSubscribed) return;
            var vanillaSelf = SkinSyncBridge.VanillaSkinForSelfEntry;
            var vanillaOthers = SkinSyncBridge.VanillaSkinForOthersEntry;
            var prefLang = SkinSyncBridge.PreferredLanguageEntry;
            if (vanillaSelf == null || vanillaOthers == null || prefLang == null) return;

            _coreSettingsSubscribed = true;
            _onVanillaSelfChanged = (_, __) =>
            {
                MenuPortraitAttacher.RefreshCurrentScene(clearCaches: false);
                DialogueResolver.RefreshAllTalkerColors();
            };
            _onVanillaOthersChanged = (_, __) =>
            {
                DialogueResolver.RefreshAllTalkerColors();
            };
            _onPreferredLangChanged = (_, __) =>
            {
                ExtraI18n.InvalidateCache();
            };

            vanillaSelf.SettingChanged += _onVanillaSelfChanged;
            vanillaOthers.SettingChanged += _onVanillaOthersChanged;
            prefLang.SettingChanged += _onPreferredLangChanged;
        }

        private static void UnbindCoreSettingEvents()
        {
            if (!_coreSettingsSubscribed) return;
            _coreSettingsSubscribed = false;

            var vanillaSelf = SkinSyncBridge.VanillaSkinForSelfEntry;
            var vanillaOthers = SkinSyncBridge.VanillaSkinForOthersEntry;
            var prefLang = SkinSyncBridge.PreferredLanguageEntry;
            if (vanillaSelf != null && _onVanillaSelfChanged != null) vanillaSelf.SettingChanged -= _onVanillaSelfChanged;
            if (vanillaOthers != null && _onVanillaOthersChanged != null) vanillaOthers.SettingChanged -= _onVanillaOthersChanged;
            if (prefLang != null && _onPreferredLangChanged != null) prefLang.SettingChanged -= _onPreferredLangChanged;

            _onVanillaSelfChanged = null;
            _onVanillaOthersChanged = null;
            _onPreferredLangChanged = null;
        }

        private static void RegisterPatches()
        {
            // 1. 游戏 Assembly-CSharp 补丁（主界面/选角立绘 5 处 + 台词字幕 6 处）
            PatchSafely(typeof(MenuExperimentBlinkStartPatch));
            PatchSafely(typeof(MenuParallaxStartPatch));
            PatchSafely(typeof(PreRunScriptMenuPortraitPatch));
            PatchSafely(typeof(PreRunScriptSelectCharPatch));
            PatchSafely(typeof(PreRunScriptUpdateCharTextPatch));

            PatchSafely(typeof(LocaleGetCharacterDialoguePatch));
            PatchSafely(typeof(LocaleGetPauseQuoteDialoguePatch));
            PatchSafely(typeof(TalkerSpeakerScopePatch));
            PatchSafely(typeof(BodySpeakerScopePatch));
            PatchSafely(typeof(TalkerSayWakeUpScopePatch));
            PatchSafely(typeof(TalkerTalkDialoguePatch));

            // 2. 动态 Harmony 注入 SkinSync 内部类（生命周期、路径/包白名单、医疗面板、UI 面板）
            SkinSyncLifecyclePatches.Install(HarmonyInstance);
            SkinSyncWoundViewPatches.Install(HarmonyInstance);
            SkinSyncUiPatches.Install(HarmonyInstance);
        }

        private static void PatchSafely(Type patchType)
        {
            try
            {
                HarmonyInstance.CreateClassProcessor(patchType).Patch();
            }
            catch (Exception ex)
            {
                ExtraLog.Error($"补丁 {patchType.Name} 安装失败：{ex}");
            }
        }
    }
}
