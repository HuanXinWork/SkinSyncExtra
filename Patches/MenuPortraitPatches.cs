using System;
using System.Reflection;
using HarmonyLib;

namespace SkinSyncExtra.Patches
{
    /// <summary>主标题眨眼立绘启动后立即挂载当前皮肤的 Menu/ 自定义或自动组装立绘。</summary>
    [HarmonyPatch(typeof(MenuExperimentBlink), "Start")]
    internal static class MenuExperimentBlinkStartPatch
    {
        private static void Postfix(MenuExperimentBlink __instance)
        {
            try { MenuPortraitAttacher.OnBlinkStarted(__instance); }
            catch (Exception ex) { ExtraLog.Warning($"MenuExperimentBlinkStartPatch 异常：{ex.Message}"); }
        }
    }

    /// <summary>同步捕获 MenuParallax 原始层坐标，防止视差 Update 覆盖自定义立绘偏移。</summary>
    [HarmonyPatch(typeof(MenuParallax), "Start")]
    internal static class MenuParallaxStartPatch
    {
        private static void Postfix(MenuParallax __instance)
        {
            try { MenuPortraitAttacher.OnParallaxStarted(__instance); }
            catch (Exception ex) { ExtraLog.Warning($"MenuParallaxStartPatch 异常：{ex.Message}"); }
        }
    }

    /// <summary>主菜单脚本启动后替换选角界面立绘与角色档案文本。</summary>
    [HarmonyPatch(typeof(PreRunScript), "Start")]
    internal static class PreRunScriptMenuPortraitPatch
    {
        private static void Postfix(PreRunScript __instance)
        {
            try { MenuPortraitAttacher.OnPreRunStarted(__instance); }
            catch (Exception ex) { ExtraLog.Warning($"PreRunScriptMenuPortraitPatch 异常：{ex.Message}"); }
        }
    }

    /// <summary>切换选角角色时刷新对应物种的档案文本覆写。</summary>
    [HarmonyPatch(typeof(PreRunScript), nameof(PreRunScript.SelectCharacter))]
    internal static class PreRunScriptSelectCharPatch
    {
        private static void Postfix(PreRunScript __instance)
        {
            try { MenuPortraitAttacher.OnCharacterSelected(__instance); }
            catch (Exception ex) { ExtraLog.Warning($"PreRunScriptSelectCharPatch 异常：{ex.Message}"); }
        }
    }

    /// <summary>原版刷新选角档案文字后叠加皮肤自定义的 selectName/selectDesc/selectQuirks。</summary>
    [HarmonyPatch]
    internal static class PreRunScriptUpdateCharTextPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(PreRunScript), "UpdateCharacterText");
        }

        private static void Postfix(PreRunScript __instance)
        {
            try { MenuPortraitAttacher.OnUpdateCharacterTextPostfix(__instance); }
            catch (Exception ex) { ExtraLog.Warning($"PreRunScriptUpdateCharTextPatch 异常：{ex.Message}"); }
        }
    }
}
