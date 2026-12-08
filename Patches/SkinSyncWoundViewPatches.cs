using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine.UI;

namespace SkinSyncExtra.Patches
{
    /// <summary>动态 Harmony 注入 SkinSyncMod.WoundViewAttacher 的全部核心生命周期与渲染入口。</summary>
    internal static class SkinSyncWoundViewPatches
    {
        internal static void Install(Harmony harmony)
        {
            Type target = SkinSyncBridge.WoundViewAttacherType;
            if (target == null)
            {
                ExtraLog.Error("SkinSyncWoundViewPatches: 未找到 SkinSyncMod.WoundViewAttacher，医疗面板增强补丁未安装。");
                return;
            }

            PatchMethod(harmony, target, "Apply", new[] { typeof(WoundView), typeof(Body) },
                prefix: nameof(ApplyPrefix), postfix: null);

            PatchMethod(harmony, target, "OnUpdateView", new[] { typeof(WoundView) },
                prefix: nameof(OnUpdateViewPrefix), postfix: null);

            PatchMethod(harmony, target, "OnTargetApplied", new[] { typeof(WoundView), typeof(Body) },
                prefix: nameof(OnTargetAppliedPrefix), postfix: null);

            PatchMethod(harmony, target, "ApplyCustomMuscleColors", new[] { typeof(WoundView) },
                prefix: nameof(ApplyCustomMuscleColorsPrefix), postfix: null);

            PatchMethod(harmony, target, "ApplyDynamicLimbImage", new[] { typeof(WoundView), typeof(Image), typeof(Body) },
                prefix: nameof(ApplyDynamicLimbImagePrefix), postfix: null);

            PatchMethod(harmony, target, "Invalidate", new[] { typeof(string) },
                prefix: nameof(InvalidatePrefix), postfix: null);

            PatchMethod(harmony, target, "ClearCaches", Type.EmptyTypes,
                prefix: nameof(ClearCachesPrefix), postfix: nameof(ClearCachesPostfix));

            PatchMethod(harmony, target, "OnSceneChanged", Type.EmptyTypes,
                prefix: null, postfix: nameof(OnSceneChangedPostfix));
        }

        private static void PatchMethod(Harmony harmony, Type targetType, string methodName, Type[] argTypes, string prefix, string postfix)
        {
            MethodInfo target = AccessTools.Method(targetType, methodName, argTypes);
            if (target == null)
            {
                ExtraLog.Error($"SkinSyncWoundViewPatches: 找不到目标方法 {targetType.Name}.{methodName}");
                return;
            }

            try
            {
                var pre = string.IsNullOrEmpty(prefix) ? null : new HarmonyMethod(typeof(SkinSyncWoundViewPatches), prefix);
                var post = string.IsNullOrEmpty(postfix) ? null : new HarmonyMethod(typeof(SkinSyncWoundViewPatches), postfix);
                harmony.Patch(target, prefix: pre, postfix: post);
            }
            catch (Exception ex)
            {
                ExtraLog.Error($"SkinSyncWoundViewPatches: 注入 {targetType.Name}.{methodName} 失败：{ex}");
            }
        }

        private static bool ApplyPrefix(WoundView __0, Body __1)
        {
            WoundViewExtraAttacher.Apply(__0, __1);
            return false;
        }

        private static bool OnUpdateViewPrefix(WoundView __0)
        {
            WoundViewExtraAttacher.OnUpdateView(__0);
            return false;
        }

        private static void OnTargetAppliedPrefix(WoundView __0)
        {
            WoundViewExtraAttacher.OnTargetAppliedPrefix(__0);
        }

        private static bool ApplyCustomMuscleColorsPrefix(WoundView __0)
        {
            WoundViewExtraAttacher.ApplyCustomMuscleColors(__0);
            return false;
        }

        private static bool ApplyDynamicLimbImagePrefix(WoundView __0, Image __1, Body __2)
        {
            WoundViewExtraAttacher.ApplyDynamicLimbImage(__0, __1, __2);
            return false;
        }

        private static void InvalidatePrefix(string __0)
        {
            WoundViewExtraAttacher.OnInvalidatePrefix(__0);
        }

        private static void ClearCachesPrefix()
        {
            WoundViewExtraAttacher.OnClearCachesPrefix();
        }

        private static void ClearCachesPostfix()
        {
            WoundViewExtraAttacher.OnClearCachesPostfix();
        }

        private static void OnSceneChangedPostfix()
        {
            WoundViewExtraAttacher.OnSceneChanged();
        }
    }
}
