using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SkinSyncExtra
{
    /// <summary>集中解析并封装对 SkinSync 核心程序集（非 UI 部分）的所有反射访问，启动时输出完整自检日志且绝不静默吞错。</summary>
    internal static class SkinSyncBridge
    {
        internal const string SkinSyncGuid = "com.Bytechey.skinsync";

        internal struct AccessoryOverrideSnapshot
        {
            public bool? Enabled;
            public int? OffX;
            public int? OffY;
            public float? Rotation;
            public int? ZOrder;
        }

        internal struct WoundSkinDataView
        {
            public Dictionary<string, Sprite> Sprites;
            public Dictionary<string, Sprite>[] SpeciesSprites;
            public List<Sprite> OwnedSprites;
            public HashSet<Sprite> ColoredSprites;
            public Dictionary<string, Vector2Int> BaseSizes;
        }

        internal static bool IsReady { get; private set; }
        internal static Assembly SkinSyncAssembly { get; private set; }

        // 核心类型
        internal static Type SkinSyncType { get; private set; }
        internal static Type SettingsType { get; private set; }
        internal static Type PathResolverType { get; private set; }
        internal static Type PackCodecType { get; private set; }
        internal static Type SkinApplierType { get; private set; }
        internal static Type WoundViewAttacherType { get; private set; }
        internal static Type WoundSkinDataType { get; private set; }
        internal static Type SessionConsumerType { get; private set; }
        internal static Type MultiplayerSenderType { get; private set; }
        internal static Type BaseSizesLoaderType { get; private set; }
        internal static Type SkinPreviewZonesType { get; private set; }

        // SkinSync 静态/实例成员
        private static FieldInfo _skinSyncInstanceField;
        private static PropertyInfo _skinSyncSettingsProp;
        private static PropertyInfo _skinSyncTogetherInstalledProp;
        private static PropertyInfo _skinSyncIsMpSessionProp;
        private static FieldInfo _skinSyncWindowField;
        private static FieldInfo _skinSyncActiveSceneField;
        private static MethodInfo _skinSyncTryGetLocalNetIdMethod;

        // SkinSyncSettings 成员
        private static PropertyInfo _setCurrentSkinProp;
        private static PropertyInfo _setVanillaSelfProp;
        private static PropertyInfo _setVanillaOthersProp;
        private static PropertyInfo _setPreferredLangProp;
        private static PropertyInfo _setSyncModeProp;
        private static PropertyInfo _setIsPassiveSyncProp;
        private static PropertyInfo _setTailDeformProp;
        private static PropertyInfo _setHideWearablesProp;
        private static PropertyInfo _setRequireEquipProp;
        private static PropertyInfo _setRenderBloodProp;
        private static PropertyInfo _setSyncAccProp;
        private static PropertyInfo _setSyncTailProp;
        private static PropertyInfo _setPackSyncProp;
        private static PropertyInfo _setPackPersistProp;
        private static PropertyInfo _setAllowPeersPersistProp;
        private static PropertyInfo _setShowLogProp;
        private static PropertyInfo _setAcceptUpdateProp;
        private static PropertyInfo _setHotkeyToggleProp;
        private static PropertyInfo _setHotkeyNextProp;
        private static PropertyInfo _setHotkeyPrevProp;
        private static PropertyInfo _setHotkeyRescanProp;
        private static MethodInfo _setGetAccessoryOverrideMethod;
        private static FieldInfo _accOvEnabledField;
        private static FieldInfo _accOvOffXField;
        private static FieldInfo _accOvOffYField;
        private static FieldInfo _accOvRotField;
        private static FieldInfo _accOvZField;

        // SkinPathResolver / SkinPackCodec / SkinApplier / SessionConsumer / MultiplayerSender / BaseSizesLoader / SkinPreviewZones
        private static MethodInfo _pathGetSkinDirMethod;
        private static MethodInfo _pathGetSkinFilesMethod;
        private static MethodInfo _pathInvalidateMethod;
        private static MethodInfo _pathIsReservedStemMethod;

        private static MethodInfo _packGetInMemoryMethod;
        private static MethodInfo _packGetInMemoryByHashMethod;
        private static MethodInfo _packGetInMemoryByNameMethod;
        private static MethodInfo _packHasReceivedPackMethod;
        private static MethodInfo _packGetReceivedPackDirMethod;
        private static MethodInfo _packIsHashLikeMethod;
        private static MethodInfo _packIsPngSafeMethod;
        private static MethodInfo _packInvalidatePackCacheMethod;

        private static PropertyInfo _applierSkinVersionProp;
        private static MethodInfo _applierGetActiveSkinForBodyMethod;
        private static MethodInfo _applierIsLocalCharacterMethod;

        private static PropertyInfo _sessionIsRunningProp;
        private static MethodInfo _mpSendSkinChangeMethod;

        private static MethodInfo _baseSizesLoadMethod;
        private static MethodInfo _baseSizesParseMethod;
        private static MethodInfo _previewZonesRenderMethod;

        // WoundViewAttacher 成员
        private static FieldInfo _wvCustomSpritesField;
        private static FieldInfo _wvTrackedImagesField;
        private static FieldInfo _wvOrigImageSpritesField;
        private static FieldInfo _wvStockImageSizesField;
        private static FieldInfo _wvOrigSrSpritesField;
        private static FieldInfo _wvLastAppliedByViewField;
        private static MethodInfo _wvRegisterActiveViewMethod;
        private static MethodInfo _wvCollectActiveViewsMethod;
        private static MethodInfo _wvGetMuscleImagesMethod;
        private static MethodInfo _wvGetOrLoadMethod;
        private static MethodInfo _wvPruneDeadImagesMethod;
        private static MethodInfo _wvComputeNativeUiSizeMethod;
        private static MethodInfo _wvTryGetStockHeadSpriteMethod;
        private static MethodInfo _wvFitToStockMethod;
        private static MethodInfo _wvRefreshAllMethod;
        private static MethodInfo _wvInvalidateMethod;
        private static MethodInfo _wvIsInsideWoundViewSubdirMethod;
        private static MethodInfo _wvIsWoundViewRelPathMethod;

        private static FieldInfo _wsdSpritesField;
        private static FieldInfo _wsdSpeciesSpritesField;
        private static FieldInfo _wsdOwnedSpritesField;
        private static FieldInfo _wsdColoredSpritesField;
        private static FieldInfo _wsdBaseSizesField;

        internal static bool Initialize()
        {
            var missing = new List<string>();
            SkinSyncAssembly = ResolveSkinSyncAssembly();
            if (SkinSyncAssembly == null)
            {
                ExtraLog.Error("SkinSyncBridge: 未找到已加载的 SkinSyncMod 程序集（com.Bytechey.skinsync），扩展功能无法启用。");
                IsReady = false;
                return false;
            }

            SkinSyncType = RequireType("SkinSyncMod.SkinSync", missing);
            SettingsType = RequireType("SkinSyncMod.SkinSyncSettings", missing);
            PathResolverType = RequireType("SkinSyncMod.SkinPathResolver", missing);
            PackCodecType = RequireType("SkinSyncMod.SkinPackCodec", missing);
            SkinApplierType = RequireType("SkinSyncMod.SkinApplier", missing);
            WoundViewAttacherType = RequireType("SkinSyncMod.WoundViewAttacher", missing);
            WoundSkinDataType = RequireType("SkinSyncMod.WoundViewAttacher+WoundSkinData", missing);
            SessionConsumerType = RequireType("SkinSyncMod.Interop.Consumers.SessionConsumer", missing);
            MultiplayerSenderType = RequireType("SkinSyncMod.Network.MultiplayerSender", missing);
            BaseSizesLoaderType = RequireType("SkinSyncMod.BaseSizesLoader", missing);
            SkinPreviewZonesType = RequireType("SkinSyncMod.SkinPreviewZones", missing);

            _skinSyncInstanceField = RequireField(SkinSyncType, "_instance", missing);
            _skinSyncSettingsProp = RequireProp(SkinSyncType, "Settings", missing);
            _skinSyncTogetherInstalledProp = RequireProp(SkinSyncType, "TogetherInstalled", missing);
            _skinSyncIsMpSessionProp = RequireProp(SkinSyncType, "IsMultiplayerSession", missing);
            _skinSyncWindowField = RequireField(SkinSyncType, "_window", missing);
            _skinSyncActiveSceneField = RequireField(SkinSyncType, "_activeSceneName", missing);
            _skinSyncTryGetLocalNetIdMethod = RequireMethod(SkinSyncType, "TryGetLocalNetId", new[] { typeof(uint).MakeByRefType() }, missing);

            _setCurrentSkinProp = RequireProp(SettingsType, "CurrentSkin", missing);
            _setVanillaSelfProp = RequireProp(SettingsType, "VanillaSkinForSelf", missing);
            _setVanillaOthersProp = RequireProp(SettingsType, "VanillaSkinForOthers", missing);
            _setPreferredLangProp = RequireProp(SettingsType, "PreferredLanguage", missing);
            _setSyncModeProp = RequireProp(SettingsType, "SyncMode", missing);
            _setIsPassiveSyncProp = RequireProp(SettingsType, "IsPassiveSyncMode", missing);
            _setTailDeformProp = RequireProp(SettingsType, "TailDeformEnabled", missing);
            _setHideWearablesProp = RequireProp(SettingsType, "HideGameWearables", missing);
            _setRequireEquipProp = RequireProp(SettingsType, "RequireEquipmentForAccessories", missing);
            _setRenderBloodProp = RequireProp(SettingsType, "RenderCustomBlood", missing);
            _setSyncAccProp = RequireProp(SettingsType, "SyncAccessories", missing);
            _setSyncTailProp = RequireProp(SettingsType, "SyncTailDeform", missing);
            _setPackSyncProp = RequireProp(SettingsType, "EnableSkinPackSync", missing);
            _setPackPersistProp = RequireProp(SettingsType, "SkinPackPersistOnDisk", missing);
            _setAllowPeersPersistProp = RequireProp(SettingsType, "AllowPeersPersistMyPack", missing);
            _setShowLogProp = RequireProp(SettingsType, "ShowLogInConsole", missing);
            _setAcceptUpdateProp = RequireProp(SettingsType, "AcceptUpdateNotice", missing);
            _setHotkeyToggleProp = RequireProp(SettingsType, "TogglePanelHotkey", missing);
            _setHotkeyNextProp = RequireProp(SettingsType, "NextSkinHotkey", missing);
            _setHotkeyPrevProp = RequireProp(SettingsType, "PrevSkinHotkey", missing);
            _setHotkeyRescanProp = RequireProp(SettingsType, "RescanSkinsHotkey", missing);
            _setGetAccessoryOverrideMethod = RequireMethod(SettingsType, "GetAccessoryOverride", new[] { typeof(string), typeof(string) }, missing);

            Type accOvType = RequireType("SkinSyncMod.SkinSyncSettings+AccessoryOverride", missing);
            _accOvEnabledField = RequireField(accOvType, "Enabled", missing);
            _accOvOffXField = RequireField(accOvType, "OffX", missing);
            _accOvOffYField = RequireField(accOvType, "OffY", missing);
            _accOvRotField = RequireField(accOvType, "Rotation", missing);
            _accOvZField = RequireField(accOvType, "ZOrder", missing);

            _pathGetSkinDirMethod = RequireMethod(PathResolverType, "GetSkinDir", new[] { typeof(string) }, missing);
            _pathGetSkinFilesMethod = RequireMethod(PathResolverType, "GetSkinFiles", new[] { typeof(string) }, missing);
            _pathInvalidateMethod = RequireMethod(PathResolverType, "Invalidate", new[] { typeof(string) }, missing);
            _pathIsReservedStemMethod = RequireMethod(PathResolverType, "IsReservedFileStem", new[] { typeof(string) }, missing);

            _packGetInMemoryMethod = RequireMethod(PackCodecType, "GetInMemory", new[] { typeof(string) }, missing);
            // 可选绑定 SkinSync 分离的名称/哈希内存缓存与内容寻址查询接口，兼容新版与原版 v1.2.10
            _packGetInMemoryByHashMethod = AccessTools.Method(PackCodecType, "GetInMemoryByHash", new[] { typeof(string) });
            _packGetInMemoryByNameMethod = AccessTools.Method(PackCodecType, "GetInMemoryByName", new[] { typeof(string) });
            _packHasReceivedPackMethod = AccessTools.Method(PackCodecType, "HasReceivedPack", new[] { typeof(string) });
            _packGetReceivedPackDirMethod = AccessTools.Method(PackCodecType, "GetReceivedPackDir", new[] { typeof(string) });
            _packIsHashLikeMethod = AccessTools.Method(PackCodecType, "IsHashLike", new[] { typeof(string) });
            _packIsPngSafeMethod = RequireMethod(PackCodecType, "IsPngDimensionsSafe", new[] { typeof(byte[]), typeof(string) }, missing);
            _packInvalidatePackCacheMethod = RequireMethod(PackCodecType, "InvalidatePackCache", new[] { typeof(string) }, missing);

            _applierSkinVersionProp = RequireProp(SkinApplierType, "SkinStateVersion", missing);
            _applierGetActiveSkinForBodyMethod = RequireMethod(SkinApplierType, "GetActiveSkinForBody", new[] { typeof(Body) }, missing);
            _applierIsLocalCharacterMethod = RequireMethod(SkinApplierType, "IsLocalCharacter", new[] { typeof(GameObject) }, missing);

            _sessionIsRunningProp = RequireProp(SessionConsumerType, "IsRunning", missing);
            _mpSendSkinChangeMethod = RequireMethod(MultiplayerSenderType, "SendSkinChange", new[] { typeof(uint), typeof(string) }, missing);

            _baseSizesLoadMethod = RequireMethod(BaseSizesLoaderType, "Load", new[] { typeof(string) }, missing);
            _baseSizesParseMethod = RequireMethod(BaseSizesLoaderType, "ParseContent", new[] { typeof(string) }, missing);
            _previewZonesRenderMethod = RequireMethod(SkinPreviewZonesType, "Render", new[]
            {
                typeof(byte[]), typeof(int), typeof(int), typeof(string), typeof(string), typeof(string),
                typeof(int), typeof(int), typeof(int), typeof(int), typeof(float), typeof(bool), typeof(float),
            }, missing);

            _wvCustomSpritesField = RequireField(WoundViewAttacherType, "_customSprites", missing);
            _wvTrackedImagesField = RequireField(WoundViewAttacherType, "_trackedImages", missing);
            _wvOrigImageSpritesField = RequireField(WoundViewAttacherType, "_origImageSprites", missing);
            _wvStockImageSizesField = RequireField(WoundViewAttacherType, "_stockImageSizes", missing);
            _wvOrigSrSpritesField = RequireField(WoundViewAttacherType, "_origSrSprites", missing);
            _wvLastAppliedByViewField = RequireField(WoundViewAttacherType, "_lastAppliedByView", missing);
            _wvRegisterActiveViewMethod = RequireMethod(WoundViewAttacherType, "RegisterActiveView", new[] { typeof(WoundView) }, missing);
            _wvCollectActiveViewsMethod = RequireMethod(WoundViewAttacherType, "CollectActiveViews", Type.EmptyTypes, missing);
            _wvGetMuscleImagesMethod = RequireMethod(WoundViewAttacherType, "GetMuscleImages", new[] { typeof(WoundView) }, missing);
            _wvGetOrLoadMethod = RequireMethod(WoundViewAttacherType, "GetOrLoad", new[] { typeof(string) }, missing);
            _wvPruneDeadImagesMethod = RequireMethod(WoundViewAttacherType, "PruneDeadImagesIfNeeded", Type.EmptyTypes, missing);
            _wvComputeNativeUiSizeMethod = RequireMethod(WoundViewAttacherType, "ComputeNativeUiSize", new[] { typeof(Image), typeof(Sprite) }, missing);
            _wvTryGetStockHeadSpriteMethod = RequireMethod(WoundViewAttacherType, "TryGetStockHeadSprite",
                new[] { typeof(WoundView), typeof(int), typeof(bool), typeof(Sprite).MakeByRefType() }, missing);
            _wvFitToStockMethod = RequireMethod(WoundViewAttacherType, "FitToStock",
                new[] { typeof(Image), typeof(Vector2), typeof(Sprite), typeof(Sprite), typeof(Dictionary<string, Vector2Int>) }, missing);
            _wvRefreshAllMethod = RequireMethod(WoundViewAttacherType, "RefreshAll", Type.EmptyTypes, missing);
            _wvInvalidateMethod = RequireMethod(WoundViewAttacherType, "Invalidate", new[] { typeof(string) }, missing);
            _wvIsInsideWoundViewSubdirMethod = RequireMethod(WoundViewAttacherType, "IsInsideWoundViewSubdir", new[] { typeof(string), typeof(string) }, missing);
            _wvIsWoundViewRelPathMethod = RequireMethod(WoundViewAttacherType, "IsWoundViewRelPath", new[] { typeof(string) }, missing);

            _wsdSpritesField = RequireField(WoundSkinDataType, "Sprites", missing);
            _wsdSpeciesSpritesField = RequireField(WoundSkinDataType, "SpeciesSprites", missing);
            _wsdOwnedSpritesField = RequireField(WoundSkinDataType, "OwnedSprites", missing);
            _wsdColoredSpritesField = RequireField(WoundSkinDataType, "ColoredSprites", missing);
            _wsdBaseSizesField = RequireField(WoundSkinDataType, "BaseSizes", missing);

            bool uiReady = SkinSyncUiBridge.Initialize(SkinSyncAssembly, missing);

            if (missing.Count > 0)
            {
                ExtraLog.Error($"SkinSyncBridge 自检失败：共缺失 {missing.Count} 项 SkinSync 目标符号 -> {string.Join(", ", missing)}");
                IsReady = false;
                return false;
            }

            IsReady = uiReady;
            ExtraLog.Info($"SkinSyncBridge 自检通过：已绑定 SkinSync 程序集 {SkinSyncAssembly.GetName().Name} v{SkinSyncAssembly.GetName().Version} 的全部核心与 UI 符号。");
            return IsReady;
        }

        private static Assembly ResolveSkinSyncAssembly()
        {
            try
            {
                if (Chainloader.PluginInfos != null
                    && Chainloader.PluginInfos.TryGetValue(SkinSyncGuid, out var info)
                    && info?.Instance != null)
                {
                    return info.Instance.GetType().Assembly;
                }
            }
            catch { }

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm == null) continue;
                try
                {
                    if (asm.GetType("SkinSyncMod.SkinSync", throwOnError: false) != null)
                        return asm;
                }
                catch { }
            }
            return null;
        }

        internal static Type RequireType(string fullName, List<string> missing)
        {
            Type t = SkinSyncAssembly?.GetType(fullName, throwOnError: false) ?? AccessTools.TypeByName(fullName);
            if (t == null) missing.Add("Type:" + fullName);
            return t;
        }

        internal static FieldInfo RequireField(Type type, string name, List<string> missing)
        {
            if (type == null) return null;
            FieldInfo f = AccessTools.Field(type, name);
            if (f == null) missing.Add($"Field:{type.Name}.{name}");
            return f;
        }

        internal static PropertyInfo RequireProp(Type type, string name, List<string> missing)
        {
            if (type == null) return null;
            PropertyInfo p = AccessTools.Property(type, name);
            if (p == null) missing.Add($"Prop:{type.Name}.{name}");
            return p;
        }

        internal static MethodInfo RequireMethod(Type type, string name, Type[] paramTypes, List<string> missing)
        {
            if (type == null) return null;
            MethodInfo m = paramTypes == null ? AccessTools.Method(type, name) : AccessTools.Method(type, name, paramTypes);
            if (m == null) missing.Add($"Method:{type.Name}.{name}");
            return m;
        }

        // ---- SkinSync 宿主状态与设置 ----

        internal static object SkinSyncInstance => _skinSyncInstanceField?.GetValue(null);
        internal static object SkinSyncSettingsObj => _skinSyncSettingsProp?.GetValue(null, null);
        internal static object SkinSyncWindowObj => SkinSyncInstance != null ? _skinSyncWindowField?.GetValue(SkinSyncInstance) : null;
        internal static bool TogetherInstalled => _skinSyncTogetherInstalledProp?.GetValue(null, null) is bool b && b;
        internal static bool IsMultiplayerSession => _skinSyncIsMpSessionProp?.GetValue(null, null) is bool b && b;
        internal static bool IsSessionRunning => _sessionIsRunningProp?.GetValue(null, null) is bool b && b;
        internal static string ActiveSceneName => SkinSyncInstance != null ? (_skinSyncActiveSceneField?.GetValue(SkinSyncInstance) as string ?? "") : "";

        internal static ConfigEntry<string> CurrentSkinEntry => ReadSetting<ConfigEntry<string>>(_setCurrentSkinProp);
        internal static ConfigEntry<bool> VanillaSkinForSelfEntry => ReadSetting<ConfigEntry<bool>>(_setVanillaSelfProp);
        internal static ConfigEntry<bool> VanillaSkinForOthersEntry => ReadSetting<ConfigEntry<bool>>(_setVanillaOthersProp);
        internal static ConfigEntry<string> PreferredLanguageEntry => ReadSetting<ConfigEntry<string>>(_setPreferredLangProp);
        internal static ConfigEntry<string> SyncModeEntry => ReadSetting<ConfigEntry<string>>(_setSyncModeProp);
        internal static ConfigEntry<bool> TailDeformEnabledEntry => ReadSetting<ConfigEntry<bool>>(_setTailDeformProp);
        internal static ConfigEntry<bool> HideGameWearablesEntry => ReadSetting<ConfigEntry<bool>>(_setHideWearablesProp);
        internal static ConfigEntry<bool> RequireEquipmentEntry => ReadSetting<ConfigEntry<bool>>(_setRequireEquipProp);
        internal static ConfigEntry<bool> RenderCustomBloodEntry => ReadSetting<ConfigEntry<bool>>(_setRenderBloodProp);
        internal static ConfigEntry<bool> SyncAccessoriesEntry => ReadSetting<ConfigEntry<bool>>(_setSyncAccProp);
        internal static ConfigEntry<bool> SyncTailDeformEntry => ReadSetting<ConfigEntry<bool>>(_setSyncTailProp);
        internal static ConfigEntry<bool> EnableSkinPackSyncEntry => ReadSetting<ConfigEntry<bool>>(_setPackSyncProp);
        internal static ConfigEntry<bool> SkinPackPersistOnDiskEntry => ReadSetting<ConfigEntry<bool>>(_setPackPersistProp);
        internal static ConfigEntry<bool> AllowPeersPersistMyPackEntry => ReadSetting<ConfigEntry<bool>>(_setAllowPeersPersistProp);
        internal static ConfigEntry<bool> ShowLogInConsoleEntry => ReadSetting<ConfigEntry<bool>>(_setShowLogProp);
        internal static ConfigEntry<bool> AcceptUpdateNoticeEntry => ReadSetting<ConfigEntry<bool>>(_setAcceptUpdateProp);
        internal static ConfigEntry<KeyboardShortcut> TogglePanelHotkeyEntry => ReadSetting<ConfigEntry<KeyboardShortcut>>(_setHotkeyToggleProp);
        internal static ConfigEntry<KeyboardShortcut> NextSkinHotkeyEntry => ReadSetting<ConfigEntry<KeyboardShortcut>>(_setHotkeyNextProp);
        internal static ConfigEntry<KeyboardShortcut> PrevSkinHotkeyEntry => ReadSetting<ConfigEntry<KeyboardShortcut>>(_setHotkeyPrevProp);
        internal static ConfigEntry<KeyboardShortcut> RescanSkinsHotkeyEntry => ReadSetting<ConfigEntry<KeyboardShortcut>>(_setHotkeyRescanProp);

        internal static string CurrentSkinValue => CurrentSkinEntry?.Value ?? "";
        internal static bool VanillaSkinForSelfValue => VanillaSkinForSelfEntry != null && VanillaSkinForSelfEntry.Value;
        internal static bool VanillaSkinForOthersValue => VanillaSkinForOthersEntry != null && VanillaSkinForOthersEntry.Value;
        internal static string PreferredLanguageValue => PreferredLanguageEntry?.Value ?? "auto";
        internal static bool IsPassiveSyncMode
        {
            get
            {
                object cfg = SkinSyncSettingsObj;
                return cfg != null && _setIsPassiveSyncProp?.GetValue(cfg, null) is bool b && b;
            }
        }

        private static T ReadSetting<T>(PropertyInfo prop) where T : class
        {
            object cfg = SkinSyncSettingsObj;
            if (cfg == null || prop == null) return null;
            return prop.GetValue(cfg, null) as T;
        }

        internal static bool TryGetAccessoryOverride(string skinId, string accId, out AccessoryOverrideSnapshot snap)
        {
            snap = default;
            object cfg = SkinSyncSettingsObj;
            if (cfg == null || _setGetAccessoryOverrideMethod == null || string.IsNullOrEmpty(skinId) || string.IsNullOrEmpty(accId))
                return false;
            object ov = _setGetAccessoryOverrideMethod.Invoke(cfg, new object[] { skinId, accId });
            if (ov == null) return false;
            snap.Enabled = _accOvEnabledField?.GetValue(ov) as bool?;
            snap.OffX = _accOvOffXField?.GetValue(ov) as int?;
            snap.OffY = _accOvOffYField?.GetValue(ov) as int?;
            snap.Rotation = _accOvRotField?.GetValue(ov) as float?;
            snap.ZOrder = _accOvZField?.GetValue(ov) as int?;
            return true;
        }

        // ---- SkinPathResolver / SkinPackCodec / SkinApplier ----

        internal static string GetSkinDir(string skinId)
        {
            if (_pathGetSkinDirMethod == null || string.IsNullOrEmpty(skinId)) return "";
            try { return _pathGetSkinDirMethod.Invoke(null, new object[] { skinId }) as string ?? ""; }
            catch { return ""; }
        }

        internal static IReadOnlyList<string> GetSkinFiles(string skinDir)
        {
            if (_pathGetSkinFilesMethod == null || string.IsNullOrEmpty(skinDir)) return Array.Empty<string>();
            try { return _pathGetSkinFilesMethod.Invoke(null, new object[] { skinDir }) as IReadOnlyList<string> ?? Array.Empty<string>(); }
            catch { return Array.Empty<string>(); }
        }

        internal static void InvalidateSkinPath(string skinId = null)
        {
            try { _pathInvalidateMethod?.Invoke(null, new object[] { skinId }); }
            catch (Exception ex) { ExtraLog.Warning("InvalidateSkinPath 失败：" + ex.Message); }
        }

        internal static bool IsReservedFileStem(string segment)
        {
            if (_pathIsReservedStemMethod == null) return false;
            try { return _pathIsReservedStemMethod.Invoke(null, new object[] { segment }) is bool b && b; }
            catch { return false; }
        }

        internal static bool IsHashLike(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (_packIsHashLikeMethod != null)
            {
                try { return _packIsHashLikeMethod.Invoke(null, new object[] { id }) is bool b && b; }
                catch { }
            }
            if (id.Length != 32) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        internal static bool HasReceivedPack(string hash)
        {
            if (string.IsNullOrEmpty(hash) || _packHasReceivedPackMethod == null) return false;
            try { return _packHasReceivedPackMethod.Invoke(null, new object[] { hash }) is bool b && b; }
            catch { return false; }
        }

        internal static string GetReceivedPackDir(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return "";
            if (_packGetReceivedPackDirMethod != null)
            {
                try { return _packGetReceivedPackDirMethod.Invoke(null, new object[] { hash }) as string ?? ""; }
                catch { }
            }
            return System.IO.Path.Combine(BepInEx.Paths.PluginPath, "CustomSprites", "_received", hash);
        }

        internal static Dictionary<string, byte[]> GetInMemoryPack(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return null;
            if (IsHashLike(skinId) && HasReceivedPack(skinId))
            {
                return GetInMemoryPackByHash(skinId);
            }
            return GetInMemoryPackByName(skinId);
        }

        internal static Dictionary<string, byte[]> GetInMemoryPackByHash(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return null;
            MethodInfo m = _packGetInMemoryByHashMethod ?? _packGetInMemoryMethod;
            if (m == null) return null;
            try { return m.Invoke(null, new object[] { hash }) as Dictionary<string, byte[]>; }
            catch { return null; }
        }

        internal static Dictionary<string, byte[]> GetInMemoryPackByName(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return null;
            MethodInfo m = _packGetInMemoryByNameMethod ?? _packGetInMemoryMethod;
            if (m == null) return null;
            try { return m.Invoke(null, new object[] { skinId }) as Dictionary<string, byte[]>; }
            catch { return null; }
        }

        /// <summary>
        /// 统一解析皮肤资产位置（磁盘目录与内存包），严格隔离远端内容哈希包与同名 32 位 hex 本地自有皮肤，
        /// 并通过 SkinPackCodec.HasReceivedPack 校验 _received/&lt;hash&gt; 完整提交状态。
        /// </summary>
        internal static void ResolveSkinAssetLocation(
            string skinId,
            out string skinDir,
            out Dictionary<string, byte[]> memPack)
        {
            skinDir = "";
            memPack = null;
            if (string.IsNullOrEmpty(skinId)) return;

            if (IsHashLike(skinId) && HasReceivedPack(skinId))
            {
                memPack = GetInMemoryPackByHash(skinId);
                string receivedDir = GetReceivedPackDir(skinId);
                if (!string.IsNullOrEmpty(receivedDir) && System.IO.Directory.Exists(receivedDir))
                {
                    skinDir = receivedDir;
                }
                return;
            }

            skinDir = GetSkinDir(skinId);
            memPack = GetInMemoryPackByName(skinId);
        }

        internal static bool IsPngDimensionsSafe(byte[] data, string context = null)
        {
            if (_packIsPngSafeMethod == null) return data != null && data.Length >= 24;
            try { return _packIsPngSafeMethod.Invoke(null, new object[] { data, context }) is bool b && b; }
            catch { return false; }
        }

        internal static void InvalidatePackCache(string skinId = null)
        {
            try { _packInvalidatePackCacheMethod?.Invoke(null, new object[] { skinId }); }
            catch (Exception ex) { ExtraLog.Warning("InvalidatePackCache 失败：" + ex.Message); }
        }

        internal static int SkinStateVersion => _applierSkinVersionProp?.GetValue(null, null) is int v ? v : 0;

        internal static string GetActiveSkinForBody(Body body)
        {
            if (_applierGetActiveSkinForBodyMethod == null || body == null) return null;
            try { return _applierGetActiveSkinForBodyMethod.Invoke(null, new object[] { body }) as string; }
            catch { return null; }
        }

        internal static bool IsLocalCharacter(GameObject playerObj)
        {
            if (_applierIsLocalCharacterMethod == null || playerObj == null) return false;
            try { return _applierIsLocalCharacterMethod.Invoke(null, new object[] { playerObj }) is bool b && b; }
            catch { return false; }
        }

        internal static Dictionary<string, Vector2Int> LoadBaseSizes(string skinId)
        {
            if (_baseSizesLoadMethod == null || string.IsNullOrEmpty(skinId)) return new Dictionary<string, Vector2Int>();
            try { return _baseSizesLoadMethod.Invoke(null, new object[] { skinId }) as Dictionary<string, Vector2Int> ?? new Dictionary<string, Vector2Int>(); }
            catch { return new Dictionary<string, Vector2Int>(); }
        }

        internal static Dictionary<string, Vector2Int> ParseBaseSizesContent(string json)
        {
            if (_baseSizesParseMethod == null || string.IsNullOrWhiteSpace(json)) return new Dictionary<string, Vector2Int>();
            try { return _baseSizesParseMethod.Invoke(null, new object[] { json }) as Dictionary<string, Vector2Int> ?? new Dictionary<string, Vector2Int>(); }
            catch { return new Dictionary<string, Vector2Int>(); }
        }

        internal static void RenderPreviewZones(byte[] canvas, int canvasW, int canvasH,
            string skinDir, string categoryDir, string partName,
            int partW, int partH, int centerX, int centerY, float rotationDeg, bool flipX, float timeSec)
        {
            if (_previewZonesRenderMethod == null) return;
            try
            {
                _previewZonesRenderMethod.Invoke(null, new object[]
                {
                    canvas, canvasW, canvasH, skinDir, categoryDir, partName,
                    partW, partH, centerX, centerY, rotationDeg, flipX, timeSec,
                });
            }
            catch { }
        }

        /// <summary>当本地皮肤内容（如 dialogue.json）更新时，失效打包缓存并向联机对端广播新内容哈希。</summary>
        internal static void BroadcastLocalSkinContentUpdated(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return;
            InvalidatePackCache(skinId);

            if (SkinSyncInstance == null || SkinSyncSettingsObj == null || IsPassiveSyncMode) return;
            if (!IsSessionRunning || string.Equals(ActiveSceneName, "PreGen", StringComparison.Ordinal)) return;
            if (!string.Equals(CurrentSkinValue, skinId, StringComparison.Ordinal)) return;

            if (!TryGetLocalNetId(out uint netId) || netId == 0) return;
            try
            {
                _mpSendSkinChangeMethod?.Invoke(null, new object[] { netId, skinId });
                ExtraLog.Info($"多人模式：本地皮肤内容已更新，已广播新内容哈希 (netId {netId} -> {skinId})");
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("BroadcastLocalSkinContentUpdated 发送失败：" + ex.Message);
            }
        }

        private static bool TryGetLocalNetId(out uint netId)
        {
            netId = 0;
            if (_skinSyncTryGetLocalNetIdMethod == null) return false;
            var args = new object[] { 0u };
            try
            {
                if (_skinSyncTryGetLocalNetIdMethod.Invoke(null, args) is bool ok && ok && args[0] is uint id)
                {
                    netId = id;
                    return id != 0;
                }
            }
            catch { }
            return false;
        }

        // ---- WoundViewAttacher 内部共享数据结构访问 ----

        internal static HashSet<Sprite> WoundCustomSprites => _wvCustomSpritesField?.GetValue(null) as HashSet<Sprite>;
        internal static Dictionary<int, Image> WoundTrackedImages => _wvTrackedImagesField?.GetValue(null) as Dictionary<int, Image>;
        internal static Dictionary<int, Sprite> WoundOrigImageSprites => _wvOrigImageSpritesField?.GetValue(null) as Dictionary<int, Sprite>;
        internal static Dictionary<int, Vector2> WoundStockImageSizes => _wvStockImageSizesField?.GetValue(null) as Dictionary<int, Vector2>;
        internal static Dictionary<int, Sprite> WoundOrigSrSprites => _wvOrigSrSpritesField?.GetValue(null) as Dictionary<int, Sprite>;

        internal static void ClearWoundLastAppliedByView()
        {
            object dict = _wvLastAppliedByViewField?.GetValue(null);
            dict?.GetType().GetMethod("Clear")?.Invoke(dict, null);
        }

        internal static void WoundRegisterActiveView(WoundView view)
            => _wvRegisterActiveViewMethod?.Invoke(null, new object[] { view });

        internal static List<WoundView> WoundCollectActiveViews()
            => _wvCollectActiveViewsMethod?.Invoke(null, null) as List<WoundView> ?? new List<WoundView>();

        internal static Image[] WoundGetMuscleImages(WoundView view)
            => _wvGetMuscleImagesMethod?.Invoke(null, new object[] { view }) as Image[];

        internal static void WoundPruneDeadImages()
            => _wvPruneDeadImagesMethod?.Invoke(null, null);

        internal static Vector2 WoundComputeNativeUiSize(Image img, Sprite sp)
            => _wvComputeNativeUiSizeMethod?.Invoke(null, new object[] { img, sp }) is Vector2 v ? v : Vector2.zero;

        internal static bool WoundTryGetStockHeadSprite(WoundView view, int charType, bool inner, out Sprite sp)
        {
            sp = null;
            if (_wvTryGetStockHeadSpriteMethod == null) return false;
            var args = new object[] { view, charType, inner, null };
            bool ok = _wvTryGetStockHeadSpriteMethod.Invoke(null, args) is bool b && b;
            sp = args[3] as Sprite;
            return ok && sp != null;
        }

        internal static void WoundFitToStock(Image img, Vector2 stockBox, Sprite stock, Sprite custom, Dictionary<string, Vector2Int> baseSizes)
            => _wvFitToStockMethod?.Invoke(null, new object[] { img, stockBox, stock, custom, baseSizes });

        internal static void WoundViewRefreshAll()
        {
            try { _wvRefreshAllMethod?.Invoke(null, null); }
            catch (Exception ex) { ExtraLog.Warning("WoundViewRefreshAll 失败：" + ex.Message); }
        }

        internal static void WoundViewInvalidate(string skinId)
        {
            try { _wvInvalidateMethod?.Invoke(null, new object[] { skinId }); }
            catch (Exception ex) { ExtraLog.Warning("WoundViewInvalidate 失败：" + ex.Message); }
        }

        internal static bool IsInsideWoundViewSubdir(string baseDir, string fullPath)
        {
            if (_wvIsInsideWoundViewSubdirMethod == null) return false;
            try { return _wvIsInsideWoundViewSubdirMethod.Invoke(null, new object[] { baseDir, fullPath }) is bool b && b; }
            catch { return false; }
        }

        internal static bool IsWoundViewRelPath(string relPath)
        {
            if (_wvIsWoundViewRelPathMethod == null) return false;
            try { return _wvIsWoundViewRelPathMethod.Invoke(null, new object[] { relPath }) is bool b && b; }
            catch { return false; }
        }

        internal static bool TryGetWoundSkinData(string skinId, out WoundSkinDataView view)
        {
            view = default;
            if (_wvGetOrLoadMethod == null || string.IsNullOrEmpty(skinId)) return false;
            object raw = _wvGetOrLoadMethod.Invoke(null, new object[] { skinId });
            if (raw == null) return false;
            view = new WoundSkinDataView
            {
                Sprites = _wsdSpritesField?.GetValue(raw) as Dictionary<string, Sprite>,
                SpeciesSprites = _wsdSpeciesSpritesField?.GetValue(raw) as Dictionary<string, Sprite>[],
                OwnedSprites = _wsdOwnedSpritesField?.GetValue(raw) as List<Sprite>,
                ColoredSprites = _wsdColoredSpritesField?.GetValue(raw) as HashSet<Sprite>,
                BaseSizes = _wsdBaseSizesField?.GetValue(raw) as Dictionary<string, Vector2Int>,
            };
            return true;
        }
    }
}
