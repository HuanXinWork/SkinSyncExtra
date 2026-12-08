using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SkinSyncExtra.Patches
{
    /// <summary>动态 Harmony 注入 SkinSync、SkinPathResolver、SkinApplier 与 SkinPackCodec，完成生命周期联动、Menu/ 贴图隔离与联机皮肤包白名单扩展。</summary>
    internal static class SkinSyncLifecyclePatches
    {
        private const int PackMagic = 0x4B505331;
        private const int MaxPackSize = 2 * 1024 * 1024;
        private const int MaxFileSize = 512 * 1024;
        private const int MaxFileCount = 256;

        private static readonly string[] ExtraPackJsonRelPaths =
        {
            "woundview.json",
            "WoundView/woundview.json",
            DialogueConfigLoader.ConfigFileName,
        };

        private static readonly string[] CorePackRootJsons =
        {
            "baseSizes.json",
            "blood.json",
            "accessories.json",
            "wings.json",
        };

        // 仅在 SkinApplier 加载贴图期间启用 Menu/ 过滤，避免影响 WoundViewAttacher 正常加载 WoundView/
        [ThreadStatic]
        private static int _skinApplierLoadDepth;

        internal static void Install(Harmony harmony)
        {
            InstallSkinSyncHooks(harmony);
            InstallSaveManagerEscHook(harmony);
            InstallPathResolverHooks(harmony);
            InstallSkinApplierHooks(harmony);
            InstallSkinPackCodecHooks(harmony);
        }

        // 可选探测 CuSaveManager 宿主 LateUpdate，确保内嵌模式调色盘开启时按 Esc 优先关调色盘而不关闭整个存档管理器
        private static void InstallSaveManagerEscHook(Harmony harmony)
        {
            try
            {
                Type smType = AccessTools.TypeByName("CasualtiesUnknown.SaveManager.Plugin");
                if (smType == null) return;
                MethodInfo lateUpdate = AccessTools.Method(smType, "LateUpdate", Type.EmptyTypes);
                if (lateUpdate == null) return;
                var pre = new HarmonyMethod(typeof(SkinSyncLifecyclePatches), nameof(SkinSyncLateUpdatePrefix));
                harmony.Patch(lateUpdate, prefix: pre);
                ExtraLog.Info("SkinSyncLifecyclePatches: 已挂载 CuSaveManager.Plugin.LateUpdate 调色盘 ESC 优先拦截。");
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("SkinSyncLifecyclePatches: 挂载 CuSaveManager ESC 钩子失败（已跳过）：" + ex.Message);
            }
        }

        private static void InstallSkinSyncHooks(Harmony harmony)
        {
            Type t = SkinSyncBridge.SkinSyncType;
            if (t == null) return;

            PatchMethod(harmony, t, "LateUpdate", Type.EmptyTypes,
                prefix: nameof(SkinSyncLateUpdatePrefix), postfix: null, finalizer: null);
            PatchMethod(harmony, t, "OnSceneLoaded", new[] { typeof(Scene), typeof(LoadSceneMode) },
                prefix: null, postfix: nameof(SkinSyncOnSceneLoadedPostfix), finalizer: null);
            PatchMethod(harmony, t, "OnApplicationQuitting", Type.EmptyTypes,
                prefix: nameof(SkinSyncOnAppQuittingPrefix), postfix: null, finalizer: null);
            PatchMethod(harmony, t, "ScanAvailableSkins", Type.EmptyTypes,
                prefix: null, postfix: nameof(SkinSyncScanAvailablePostfix), finalizer: null);
            PatchMethod(harmony, t, "SwitchToSkin", new[] { typeof(string) },
                prefix: null, postfix: nameof(SkinSyncSwitchToSkinPostfix), finalizer: null);
        }

        private static void InstallPathResolverHooks(Harmony harmony)
        {
            Type t = SkinSyncBridge.PathResolverType;
            if (t == null) return;

            PatchMethod(harmony, t, "HasMarker", new[] { typeof(string) },
                prefix: null, postfix: nameof(PathResolverHasMarkerPostfix), finalizer: null);
            PatchMethod(harmony, t, "HasAnyContent", new[] { typeof(string) },
                prefix: null, postfix: nameof(PathResolverHasAnyContentPostfix), finalizer: null);
            PatchMethod(harmony, t, "Invalidate", new[] { typeof(string) },
                prefix: null, postfix: nameof(PathResolverInvalidatePostfix), finalizer: null);
        }

        private static void InstallSkinApplierHooks(Harmony harmony)
        {
            Type applier = SkinSyncBridge.SkinApplierType;
            Type wv = SkinSyncBridge.WoundViewAttacherType;
            if (applier == null) return;

            PatchMethod(harmony, applier, "LoadCharacterSprites", new[] { typeof(string) },
                prefix: nameof(EnterSkinApplierLoadPrefix), postfix: null, finalizer: nameof(ExitSkinApplierLoadFinalizer));
            PatchMethod(harmony, applier, "TryLoadFromMemoryPack", new[] { typeof(string), typeof(Dictionary<string, Sprite>) },
                prefix: nameof(EnterSkinApplierLoadPrefix), postfix: null, finalizer: nameof(ExitSkinApplierLoadFinalizer));

            if (wv != null)
            {
                PatchMethod(harmony, wv, "IsInsideWoundViewSubdir", new[] { typeof(string), typeof(string) },
                    prefix: null, postfix: nameof(SkipMenuInDiskLoadPostfix), finalizer: null);
                PatchMethod(harmony, wv, "IsWoundViewRelPath", new[] { typeof(string) },
                    prefix: null, postfix: nameof(SkipMenuInMemLoadPostfix), finalizer: null);
            }

            PatchMethod(harmony, applier, "ApplySkinToPlayer", new[] { typeof(GameObject), typeof(string), typeof(int) },
                prefix: null, postfix: nameof(RefreshTalkerColorForGoPostfix), finalizer: null);
            PatchMethod(harmony, applier, "EnsureUnassignedRemoteVanilla", new[] { typeof(GameObject), typeof(int) },
                prefix: null, postfix: nameof(RefreshTalkerColorForGoPostfix), finalizer: null);
            PatchMethod(harmony, applier, "RestoreVanillaSkin", new[] { typeof(GameObject) },
                prefix: null, postfix: nameof(RefreshTalkerColorForGoPostfix), finalizer: null);

            PatchMethod(harmony, applier, "ReapplyForSkin", new[] { typeof(string) },
                prefix: nameof(ReapplyForSkinPrefix), postfix: nameof(RefreshAllTalkerColorsPostfix), finalizer: null);
            PatchMethod(harmony, applier, "ReloadAllCachedSkins", Type.EmptyTypes,
                prefix: nameof(ReloadAllCachedSkinsPrefix), postfix: nameof(RefreshAllTalkerColorsPostfix), finalizer: null);
        }

        private static void InstallSkinPackCodecHooks(Harmony harmony)
        {
            Type codec = SkinSyncBridge.PackCodecType;
            if (codec == null) return;

            PatchMethod(harmony, codec, "IsSafeRelPath", new[] { typeof(string) },
                prefix: null, postfix: nameof(PackIsSafeRelPathPostfix), finalizer: null);
            PatchMethod(harmony, codec, "TryPackDirectory", new[] { typeof(string), typeof(string) },
                prefix: null, postfix: nameof(PackTryPackDirectoryPostfix), finalizer: null);
        }

        private static void PatchMethod(
            Harmony harmony, Type targetType, string methodName, Type[] argTypes,
            string prefix, string postfix, string finalizer)
        {
            MethodInfo target = AccessTools.Method(targetType, methodName, argTypes);
            if (target == null)
            {
                ExtraLog.Error($"SkinSyncLifecyclePatches: 找不到目标方法 {targetType.Name}.{methodName}");
                return;
            }
            try
            {
                var pre = string.IsNullOrEmpty(prefix) ? null : new HarmonyMethod(typeof(SkinSyncLifecyclePatches), prefix);
                var post = string.IsNullOrEmpty(postfix) ? null : new HarmonyMethod(typeof(SkinSyncLifecyclePatches), postfix);
                var fin = string.IsNullOrEmpty(finalizer) ? null : new HarmonyMethod(typeof(SkinSyncLifecyclePatches), finalizer);
                harmony.Patch(target, prefix: pre, postfix: post, finalizer: fin);
            }
            catch (Exception ex)
            {
                ExtraLog.Error($"SkinSyncLifecyclePatches: 注入 {targetType.Name}.{methodName} 失败：{ex}");
            }
        }

        // ---- SkinSync 生命周期回调 ----

        // 同帧内 SkinSync 与 CuSaveManager 的 LateUpdate 会依次执行；记录已消费帧号防后者把同一 Esc 当成关窗键
        private static int _escConsumedFrame = -1;

        private static bool SkinSyncLateUpdatePrefix()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                int frame = Time.frameCount;
                if (_escConsumedFrame == frame) return false;
                if (ExtraUiController.TryCloseAnyOpenPalette())
                {
                    _escConsumedFrame = frame;
                    return false;
                }
            }
            return true;
        }

        private static void SkinSyncOnSceneLoadedPostfix(Scene __0, LoadSceneMode __1)
        {
            if (__1 == LoadSceneMode.Additive) return;
            DialogueResolver.OnSceneChanged();
            if (__0.name == "PreGen")
            {
                DialogueConfigLoader.ClearRemoteHashCaches();
                WoundViewConfigLoader.ClearRemoteHashCaches();
                SkinPaletteExtractor.ClearRemoteHashCaches();
            }
            else
            {
                MenuPortraitAttacher.DisposeSceneResources();
            }
        }

        private static void SkinSyncOnAppQuittingPrefix()
        {
            SkinSyncExtraPlugin.DisposeAllResources();
        }

        private static void SkinSyncScanAvailablePostfix()
        {
            MenuPortraitAttacher.RefreshCurrentScene(clearCaches: true);
            DialogueResolver.InvalidateAndRefresh(clearConfigCache: true);
        }

        private static void SkinSyncSwitchToSkinPostfix()
        {
            MenuPortraitAttacher.RefreshCurrentScene(clearCaches: false);
            DialogueResolver.RefreshAllTalkerColors();
        }

        // ---- SkinPathResolver 扩展 ----

        private static void PathResolverHasMarkerPostfix(string __0, ref bool __result)
        {
            if (__result || string.IsNullOrEmpty(__0)) return;
            try
            {
                if (Directory.Exists(Path.Combine(__0, MenuPortraitConfigLoader.MenuDirName))
                    || Directory.Exists(Path.Combine(__0, "WoundView")))
                {
                    __result = true;
                }
            }
            catch { }
        }

        private static void PathResolverHasAnyContentPostfix(string __0, ref bool __result)
        {
            if (__result || string.IsNullOrEmpty(__0)) return;
            try
            {
                if (HasAssetFile(Path.Combine(__0, MenuPortraitConfigLoader.MenuDirName))
                    || HasAssetFile(Path.Combine(__0, "WoundView")))
                {
                    __result = true;
                }
            }
            catch { }
        }

        private static void PathResolverInvalidatePostfix(string __0)
        {
            // 远端皮肤包解包落盘或磁盘重扫触发 SkinPathResolver.Invalidate 时，同步清除扩展配置缓存，防台词/医疗配置陈旧
            DialogueConfigLoader.Invalidate(__0);
            WoundViewConfigLoader.Invalidate(__0);
            MenuPortraitConfigLoader.Invalidate(__0);
            SkinPaletteExtractor.Invalidate(__0);
        }

        private static bool HasAssetFile(string dir)
        {
            if (!Directory.Exists(dir)) return false;
            foreach (string fp in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                if (fp.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    || fp.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        // ---- SkinApplier Menu/ 贴图隔离与缓存/台词色同步 ----

        private static void EnterSkinApplierLoadPrefix()
        {
            _skinApplierLoadDepth++;
        }

        private static Exception ExitSkinApplierLoadFinalizer(Exception __exception)
        {
            if (_skinApplierLoadDepth > 0) _skinApplierLoadDepth--;
            return __exception;
        }

        private static void SkipMenuInDiskLoadPostfix(string __0, string __1, ref bool __result)
        {
            if (!__result && _skinApplierLoadDepth > 0 && MenuPortraitConfigLoader.IsInsideMenuSubdir(__0, __1))
            {
                __result = true;
            }
        }

        private static void SkipMenuInMemLoadPostfix(string __0, ref bool __result)
        {
            if (!__result && _skinApplierLoadDepth > 0 && MenuPortraitConfigLoader.IsMenuRelPath(__0))
            {
                __result = true;
            }
        }

        private static void RefreshTalkerColorForGoPostfix(GameObject __0)
        {
            if (__0 == null) return;
            Body body = __0.GetComponentInChildren<Body>(true);
            if (body != null) DialogueResolver.RefreshTalkerColorForBody(body);
        }

        private static void ReapplyForSkinPrefix(string __0)
        {
            if (string.IsNullOrEmpty(__0)) return;
            DialogueConfigLoader.Invalidate(__0);
            SkinPaletteExtractor.Invalidate(__0);
            WoundViewConfigLoader.Invalidate(__0);
        }

        private static void ReloadAllCachedSkinsPrefix()
        {
            DialogueConfigLoader.Invalidate(null);
            MenuPortraitConfigLoader.Invalidate(null);
            WoundViewConfigLoader.Invalidate(null);
            SkinPaletteExtractor.Invalidate(null);
        }

        private static void RefreshAllTalkerColorsPostfix()
        {
            DialogueResolver.RefreshAllTalkerColors();
        }

        // ---- SkinPackCodec 白名单扩展与 Menu/ 拦截 ----

        internal static void PackIsSafeRelPathPostfix(string __0, ref bool __result)
        {
            if (string.IsNullOrEmpty(__0)) return;
            // 主界面立绘仅在本机 PreGen 生效且体积较大，强行拦截以免超 2MB 上限或污染内容哈希
            if (MenuPortraitConfigLoader.IsMenuRelPath(__0))
            {
                __result = false;
                return;
            }

            if (!__result && IsExtraPackJsonPath(__0) && PassesStrictPathSafety(__0))
            {
                __result = true;
            }
        }

        internal static void PackTryPackDirectoryPostfix(string __0, string __1, ref byte[] __result)
        {
            if (string.IsNullOrEmpty(__0) || string.IsNullOrEmpty(__1) || !Directory.Exists(__1)) return;

            var extras = new List<KeyValuePair<string, byte[]>>(3);
            for (int i = 0; i < ExtraPackJsonRelPaths.Length; i++)
            {
                string rel = ExtraPackJsonRelPaths[i];
                string fullPath = Path.Combine(__1, rel);
                if (!File.Exists(fullPath)) continue;
                try
                {
                    // 先查 FileInfo.Length 再读盘，避免把超 512 KiB 的异常大文件整块读入内存
                    long len = new FileInfo(fullPath).Length;
                    if (len <= 0) continue;
                    if (len > MaxFileSize)
                    {
                        ExtraLog.Warning($"SkinPackCodec 扩展：跳过超大配置文件 ({rel}, {len} bytes > {MaxFileSize} bytes)。");
                        continue;
                    }
                    byte[] data = File.ReadAllBytes(fullPath);
                    if (data.Length == 0 || data.Length > MaxFileSize) continue;
                    extras.Add(new KeyValuePair<string, byte[]>(rel, data));
                }
                catch (Exception ex)
                {
                    ExtraLog.Warning($"SkinPackCodec 扩展：读取配置文件失败 ({rel})：{ex.Message}");
                }
            }

            // H2：不含任何扩展 JSON 且核心输出不含 Menu/ 项时，保持原样零重编码，最大化兼容未装扩展的混装环境
            if (extras.Count == 0 && (__result == null || !PayloadContainsMenuEntry(__result)))
            {
                return;
            }

            // H1：核心打包返回 null 且目录存在有效核心贴图/配置时，说明核心因超限（>256 文件或 >2 MiB 等）拒绝了打包，
            // 绝不可将其改写成仅含扩展 JSON 的无贴图残包！仅当目录确实完全无核心可打包文件时才允许打纯扩展包。
            if (__result == null)
            {
                if (DirectoryHasAnyCorePackableFile(__1))
                {
                    return;
                }
                if (extras.Count == 0) return;
            }

            var merged = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (__result != null)
            {
                if (!TryDecodeRawEntries(__result, out string decodedId, out var existing))
                {
                    // 解码核心输出失败时保留原结果不吞贴图
                    ExtraLog.Warning($"SkinPackCodec 扩展：无法解码核心打包输出 ({__0})，保持原始结果以避免丢失贴图。");
                    return;
                }
                if (!string.IsNullOrEmpty(decodedId)) __0 = decodedId;
                foreach (var kv in existing)
                {
                    if (MenuPortraitConfigLoader.IsMenuRelPath(kv.Key)) continue;
                    merged[kv.Key] = kv.Value;
                }
            }

            for (int i = 0; i < extras.Count; i++)
            {
                merged[extras[i].Key] = extras[i].Value;
            }

            if (merged.Count == 0)
            {
                __result = null;
                return;
            }
            if (merged.Count > MaxFileCount)
            {
                ExtraLog.Warning($"SkinPackCodec 扩展：皮肤文件总数 {merged.Count} 超过上限 {MaxFileCount}，打包已中止。");
                __result = null;
                return;
            }

            var sorted = new List<KeyValuePair<string, byte[]>>(merged.Count);
            foreach (var kv in merged)
            {
                if (string.IsNullOrEmpty(kv.Key) || Encoding.UTF8.GetByteCount(kv.Key) > 256
                    || kv.Value == null || kv.Value.Length == 0 || kv.Value.Length > MaxFileSize)
                {
                    ExtraLog.Warning($"SkinPackCodec 扩展：条目 {kv.Key} 超出路径/体积安全上限，打包已中止。");
                    __result = null;
                    return;
                }
                sorted.Add(kv);
            }
            // 与 SkinPackCodec.EncodeFiles 保持完全一致的 Ordinal 确定性排序，确保跨机器内容哈希 100% 相同
            sorted.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            __result = EncodeRawEntries(__0, sorted);
        }

        /// <summary>检测目录内是否存在任意会被 SkinSync 核心打包器收集的有效非 Menu/ 文件，用于区分“纯扩展目录”与“核心超限拒打”。</summary>
        private static bool DirectoryHasAnyCorePackableFile(string baseDir)
        {
            try
            {
                for (int i = 0; i < CorePackRootJsons.Length; i++)
                {
                    string fp = Path.Combine(baseDir, CorePackRootJsons[i]);
                    if (File.Exists(fp) && new FileInfo(fp).Length > 0) return true;
                }
                foreach (string fp in Directory.EnumerateFiles(baseDir, "*.png", SearchOption.AllDirectories))
                {
                    if (MenuPortraitConfigLoader.IsInsideMenuSubdir(baseDir, fp)) continue;
                    if (new FileInfo(fp).Length > 0) return true;
                }
                foreach (string fp in Directory.EnumerateFiles(baseDir, "*.zones.json", SearchOption.AllDirectories))
                {
                    if (MenuPortraitConfigLoader.IsInsideMenuSubdir(baseDir, fp)) continue;
                    if (new FileInfo(fp).Length > 0) return true;
                }
            }
            catch
            {
                // 无法安全判定时保守认为存在核心文件，防止吞掉失败
                return true;
            }
            return false;
        }

        private static bool IsExtraPackJsonPath(string relPath)
        {
            return relPath.Equals(DialogueConfigLoader.ConfigFileName, StringComparison.OrdinalIgnoreCase)
                || relPath.Equals("woundview.json", StringComparison.OrdinalIgnoreCase)
                || relPath.Equals("WoundView/woundview.json", StringComparison.OrdinalIgnoreCase);
        }

        private static bool PassesStrictPathSafety(string p)
        {
            if (string.IsNullOrEmpty(p) || p.Length > 256) return false;
            if (p.IndexOf("..", StringComparison.Ordinal) >= 0) return false;
            if (p[0] == '/' || p[0] == '\\' || char.IsWhiteSpace(p[0]) || char.IsWhiteSpace(p[p.Length - 1])) return false;
            if (p.Length >= 2 && p[1] == ':') return false;

            string[] segs = p.Split('/');
            for (int i = 0; i < segs.Length; i++)
            {
                string s = segs[i];
                if (string.IsNullOrEmpty(s) || s == "." || s[s.Length - 1] == '.' || char.IsWhiteSpace(s[s.Length - 1]))
                    return false;
                if (SkinSyncBridge.IsReservedFileStem(s)) return false;
            }

            for (int i = 0; i < p.Length; i++)
            {
                char c = p[i];
                if (char.IsControl(c)) return false;
                if (c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                    return false;
            }
            return true;
        }

        private static bool PayloadContainsMenuEntry(byte[] payload)
        {
            if (!TryDecodeRawEntries(payload, out _, out var entries)) return false;
            for (int i = 0; i < entries.Count; i++)
            {
                if (MenuPortraitConfigLoader.IsMenuRelPath(entries[i].Key)) return true;
            }
            return false;
        }

        private static bool TryDecodeRawEntries(
            byte[] payload, out string skinId, out List<KeyValuePair<string, byte[]>> entries)
        {
            skinId = null;
            entries = null;
            if (payload == null || payload.Length < 16 || payload.Length > MaxPackSize) return false;
            try
            {
                using (var ms = new MemoryStream(payload))
                using (var br = new BinaryReader(ms))
                {
                    if (br.ReadInt32() != PackMagic) return false;
                    int idLen = br.ReadInt32();
                    if (idLen <= 0 || idLen > 128) return false;
                    byte[] idBytes = br.ReadBytes(idLen);
                    if (idBytes.Length != idLen) return false;
                    skinId = Encoding.UTF8.GetString(idBytes);

                    int count = br.ReadInt32();
                    if (count <= 0 || count > MaxFileCount) return false;
                    var list = new List<KeyValuePair<string, byte[]>>(count);
                    for (int i = 0; i < count; i++)
                    {
                        int pl = br.ReadInt32();
                        if (pl <= 0 || pl > 256) return false;
                        byte[] pathBytes = br.ReadBytes(pl);
                        if (pathBytes.Length != pl) return false;
                        string path = Encoding.UTF8.GetString(pathBytes);

                        int dl = br.ReadInt32();
                        if (dl <= 0 || dl > MaxFileSize) return false;
                        byte[] data = br.ReadBytes(dl);
                        if (data.Length != dl) return false;
                        list.Add(new KeyValuePair<string, byte[]>(path, data));
                    }
                    entries = list;
                    return ms.Position == ms.Length;
                }
            }
            catch
            {
                return false;
            }
        }

        private static byte[] EncodeRawEntries(string skinId, List<KeyValuePair<string, byte[]>> files)
        {
            byte[] idBytes = Encoding.UTF8.GetBytes(skinId ?? "");
            if (idBytes.Length == 0 || idBytes.Length > 128) return null;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(PackMagic);
                bw.Write(idBytes.Length);
                bw.Write(idBytes);
                bw.Write(files.Count);
                for (int i = 0; i < files.Count; i++)
                {
                    byte[] pathBytes = Encoding.UTF8.GetBytes(files[i].Key);
                    if (pathBytes.Length == 0 || pathBytes.Length > 256) return null;
                    bw.Write(pathBytes.Length);
                    bw.Write(pathBytes);
                    bw.Write(files[i].Value.Length);
                    bw.Write(files[i].Value);
                }
                bw.Flush();
                if (ms.Length > MaxPackSize)
                {
                    ExtraLog.Warning($"SkinPackCodec 扩展：皮肤包 {skinId} 重编码后 {ms.Length} bytes 超过传输上限 {MaxPackSize}，无法同步。");
                    return null;
                }
                return ms.ToArray();
            }
        }
    }
}
