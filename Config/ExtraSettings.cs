using BepInEx.Configuration;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>独立管理 SkinSyncExtra 的视觉与医疗面板配色配置（写入 com.huanxin.skinsync.extra.cfg，绝不污染 SkinSync 自身配置）。</summary>
    internal sealed class ExtraSettings
    {
        internal const string DefaultWoundPanelBgHex = "#2D4230";
        internal const string DefaultWoundPanelAccentHex = "#2FE081";
        internal const string DefaultWoundPanelTextHex = "#18B93B";
        internal const string DefaultWoundPanelCritHex = "#FF0008";

        internal ConfigEntry<bool> ReplaceMenuPortrait { get; }
        internal ConfigEntry<bool> AutoGenerateMenuPortrait { get; }
        internal ConfigEntry<bool> AutoGenerateSelectPortraits { get; }
        internal ConfigEntry<bool> ReplaceCharacterDialogue { get; }
        internal ConfigEntry<bool> ReplaceWoundView { get; }
        internal ConfigEntry<bool> AutoGenerateWoundViewBody { get; }

        internal ConfigEntry<bool> WoundPanelColorEnabled { get; }
        internal ConfigEntry<string> WoundPanelBgColor { get; }
        internal ConfigEntry<string> WoundPanelAccentColor { get; }
        internal ConfigEntry<string> WoundPanelTextColor { get; }
        internal ConfigEntry<string> WoundPanelCritTextColor { get; }

        internal ExtraSettings(ConfigFile config)
        {
            ReplaceMenuPortrait = config.Bind("Visual", "ReplaceMenuPortrait", true,
                "是否按当前皮肤 Menu/ 目录（或自动生成）替换游戏主标题立绘、选角卡片立绘与角色简介文本。");

            AutoGenerateMenuPortrait = config.Bind("Visual", "AutoGenerateMenuPortrait", true,
                "皮肤未提供 Menu/portrait.png 时，是否按皮肤真实肢体、睁闭眼帧、翅膀与配件组装主标题 3 帧眨眼角色与匹配白描边。自定义贴图始终优先。");

            AutoGenerateSelectPortraits = config.Bind("Visual", "AutoGenerateSelectPortraits", true,
                "皮肤未提供 Menu/select.png 时，是否按皮肤真实部件组装选角界面 3 槽位姿态角色并配套生成匹配白色选中轮廓。自定义贴图始终优先。");

            ReplaceCharacterDialogue = config.Bind("Visual", "ReplaceCharacterDialogue", true,
                "是否按皮肤 dialogue.json 替换角色游戏内头顶语音字幕与暂停语录。");

            ReplaceWoundView = config.Bind("Visual", "ReplaceWoundView", true,
                "是否替换医疗面板（WoundView）身体剪影、终端面板颜色与面板文字颜色。");

            AutoGenerateWoundViewBody = config.Bind("Visual", "AutoGenerateWoundViewBody", true,
                "皮肤未提供 WoundView/ 身体贴图时，是否自动按皮肤头部特征（耳型/角/颊毛）与翅膀生成原版黑白红风格的纯白剪影图。自定义贴图始终优先。");

            WoundPanelColorEnabled = config.Bind("WoundPanel", "CustomColorsEnabled", false,
                "是否在游戏内启用全局自定义医疗终端面板背景、图标线条与面板文字颜色（支持实时调节，不改变中间身体图原版配色）。");
            WoundPanelBgColor = config.Bind("WoundPanel", "PanelBgColor", DefaultWoundPanelBgHex,
                "医疗终端面板暗屏底色（#RRGGBB，原版默认暗绿 #2D4230）。");
            WoundPanelAccentColor = config.Bind("WoundPanel", "PanelAccentColor", DefaultWoundPanelAccentHex,
                "医疗终端图标、进度条与心电图线条颜色（#RRGGBB，原版默认亮绿 #2FE081）。");
            WoundPanelTextColor = config.Bind("WoundPanel", "PanelTextColor", DefaultWoundPanelTextHex,
                "医疗终端面板常规文字颜色（#RRGGBB，原版默认绿色 #18B93B）。");
            WoundPanelCritTextColor = config.Bind("WoundPanel", "PanelCritTextColor", DefaultWoundPanelCritHex,
                "医疗终端危急闪烁文字颜色（#RRGGBB，原版默认警示红 #FF0008）。");
        }

        internal void ApplyWoundPanelColors(string bgHex, string accentHex, string textHex, string critHex, bool enable)
        {
            WoundPanelBgColor.Value = NormalizeHexOrFallback(bgHex, DefaultWoundPanelBgHex);
            WoundPanelAccentColor.Value = NormalizeHexOrFallback(accentHex, DefaultWoundPanelAccentHex);
            WoundPanelTextColor.Value = NormalizeHexOrFallback(textHex, DefaultWoundPanelTextHex);
            WoundPanelCritTextColor.Value = NormalizeHexOrFallback(critHex, DefaultWoundPanelCritHex);
            WoundPanelColorEnabled.Value = enable;
        }

        internal void ResetWoundPanelColors()
        {
            ApplyWoundPanelColors(
                DefaultWoundPanelBgHex,
                DefaultWoundPanelAccentHex,
                DefaultWoundPanelTextHex,
                DefaultWoundPanelCritHex,
                enable: false);
        }

        private static string NormalizeHexOrFallback(string hex, string fallback)
        {
            Color? parsed = DialogueConfigLoader.ParseHexColor(hex);
            if (!parsed.HasValue) return fallback;
            Color32 c = parsed.Value;
            return $"#{c.r:X2}{c.g:X2}{c.b:X2}";
        }
    }
}
