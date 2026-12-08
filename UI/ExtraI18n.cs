using System.Collections.Generic;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>管理 SkinSyncExtra 的全部中英文界面文本，同步跟随 SkinSyncI18n 当前激活语言并在缺失时回退核心词库。</summary>
    internal static class ExtraI18n
    {
        private static readonly Dictionary<string, string> _zh = new Dictionary<string, string>
        {
            ["sw.replace_menu_portrait"] = "替换主界面立绘、选角角色图与角色简介（自定义贴图优先）",
            ["sw.auto_gen_menu_portrait"] = "无自定义立绘时按皮肤部件组装主标题 3 帧眨眼角色",
            ["sw.auto_gen_select_portraits"] = "无自定义选角图时按皮肤部件组装 3 槽位角色与匹配白轮廓",
            ["sw.replace_character_dialogue"] = "按皮肤 dialogue.json 替换角色游戏内语音字幕与暂停语录",
            ["sw.replace_wound_view"] = "自定义医疗面板身体剪影、终端面板颜色与面板文字颜色",
            ["sw.auto_gen_wound_body"] = "无自定义身体图时自动生成原版黑白红风格头部与翅膀剪影",

            ["sec.menu_dialogue"] = "主界面立绘与语音字幕",
            ["status.menu_portrait_detected"] = "主界面立绘（Menu/）：已检测到自定义资源（优先使用贴图）",
            ["status.menu_portrait_auto"] = "主界面立绘（Menu/）：未配置自定义贴图（已启用皮肤部件自动组装）",
            ["status.menu_portrait_missing"] = "主界面立绘（Menu/）：未配置（沿用原版）",
            ["status.dialogue_loaded"] = "角色语音字幕（dialogue.json）：已加载 {0} 个台词键，暂停语录组 {1} 项",
            ["status.dialogue_missing"] = "角色语音字幕（dialogue.json）：未配置（沿用原版）",
            ["status.wound_view_loaded"] = "医疗面板（WoundView/）：已加载 {0} 张自定义身体图，终端配色：{1}",
            ["status.wound_view_auto"] = "医疗面板（WoundView/）：身体图 {0}，终端配色：{1}",
            ["status.wound_body_auto"] = "自动生成（原版黑白红剪影）",
            ["status.wound_body_vanilla"] = "沿用原版",
            ["status.wound_view_missing"] = "医疗面板（WoundView/）：未配置（沿用原版）",
            ["status.wound_theme_global"] = "游戏内实时自定义",
            ["status.wound_theme_yes"] = "皮肤配置已启用",
            ["status.wound_theme_no"] = "原版绿",
            ["btn.export_dialogue_template"] = "导出台词模板",
            ["btn.reload_menu_dialogue"] = "重新加载立绘 / 台词 / 医疗",
            ["btn.open_wound_panel_colors"] = "调整医疗面板颜色 →",
            ["msg.dialogue_template_exported"] = "已导出模板到当前皮肤目录：{0}（改名为 dialogue.json 生效）",
            ["msg.dialogue_template_failed"] = "导出模板失败：{0}",
            ["msg.menu_dialogue_reloaded"] = "已重新加载主界面立绘、角色台词与医疗面板配置",

            ["sec.wound_panel_colors"] = "医疗面板颜色（实时生效）",
            ["btn.wound_rgb_expand"] = "RGB 数值微调（点击展开）",
            ["btn.wound_rgb_collapse"] = "RGB 数值微调（点击收起）",
            ["btn.wound_palette_open"] = "调色盘",
            ["fmt.wound_palette_editing"] = "RGB 调色盘 · {0}",
            ["btn.wound_palette_close"] = "关闭",
            ["hint.wound_palette_popup"] = "拖动顶栏可移动 · ESC / 点外部暗区或 [×] 关闭",
            ["sw.wound_panel_colors_enable"] = "启用自定义医疗终端面板底色、图标线条与文字颜色",
            ["preset.wound_vanilla"] = "原版绿",
            ["preset.wound_glacier"] = "冰川蓝",
            ["preset.wound_amber"] = "琥珀金",
            ["preset.wound_sakura"] = "樱花粉",
            ["preset.wound_cyber"] = "赛博紫",
            ["preset.wound_crimson"] = "猩红警戒",
            ["preset.wound_mono"] = "霜白极简",
            ["lbl.wound_color_bg"] = "面板底色",
            ["lbl.wound_color_accent"] = "图标/线条",
            ["lbl.wound_color_text"] = "面板文字",
            ["lbl.wound_color_crit"] = "危急警示",
            ["btn.wound_panel_match_skin"] = "一键匹配当前皮肤色",
            ["btn.wound_panel_reset"] = "恢复原版绿",
            ["hint.wound_panel_colors"] = "提示：点击上方 #RRGGBB 调色盘按钮会弹出可拖动的局内 RGB 调色盘窗口，也可展开 RGB 数值微调手动拉杠；仅修改医疗终端屏底、图标线条与面板文字，中间身体图保持原版黑白红伤势显示。",

            ["lbl.search"] = "搜索：",
            ["lbl.acc_empty_badge"] = "[无配件]",
            ["fmt.acc_summary_badge"] = "[已启用 {0} / 共 {1}]",
            ["btn.filter_enabled_only"] = "仅看已启用",
            ["btn.collapse_all_items"] = "全部收起",
            ["fmt.search_match_count"] = "当前显示 {0} / {1} 项",
            ["msg.no_matching_accessories"] = "未找到匹配的配件，请调整关键词或筛选条件。",

            ["sec.dialogue_config"] = "台词配置",
            ["fmt.dlg_summary_badge"] = "[已自定义 {0} / 共 {1}]",
            ["lbl.dlg_mode"] = "合并模式：",
            ["btn.dlg_mode_replace"] = "替换 (replace)",
            ["btn.dlg_mode_append"] = "追加 (append)",
            ["lbl.dlg_text_color"] = "字幕颜色：",
            ["btn.apply"] = "应用",
            ["lbl.dlg_full_mouth"] = "满嘴字符：",
            ["lbl.dlg_underwater"] = "水下字符：",
            ["btn.dlg_save_chars"] = "保存字符",
            ["btn.dlg_filter_all"] = "全部",
            ["btn.dlg_filter_custom"] = "已自定义",
            ["btn.dlg_filter_lines"] = "角色台词",
            ["btn.dlg_filter_pause"] = "暂停语录",
            ["btn.show_all_matches"] = "展开剩余 {0} 项",
            ["btn.show_compact_matches"] = "仅看前 {0} 项",
            ["msg.no_matching_dialogue"] = "未找到匹配的台词条目，可按英文键名或中文台词内容搜索。",
            ["tag.dlg_custom"] = "[自定义]",
            ["tag.dlg_vanilla"] = "[原版]",
            ["scope.dlg_root"] = "通用",
            ["scope.dlg_pause"] = "暂停语录",
            ["fmt.dlg_entry_meta"] = "键名：{0}  ·  作用域：{1}  ·  当前 {2} 句",
            ["btn.dlg_save_entry"] = "保存到 dialogue.json",
            ["btn.dlg_revert_entry"] = "还原编辑",
            ["btn.dlg_restore_vanilla"] = "恢复原版",
            ["msg.dlg_saved_header"] = "已保存 dialogue.json 顶层设置并立即生效。",
            ["msg.dlg_saved_entry"] = "已保存台词「{0}」并立即生效。",
            ["msg.dlg_restored_entry"] = "已移除自定义台词「{0}」，恢复游戏原版。",
            ["msg.dlg_saved_oversize"] = "已保存到本地（{0} KiB），但超过 512 KiB 联机同步上限，对端无法同步。",
            ["msg.dlg_save_failed"] = "保存 dialogue.json 失败：{0}",
            ["msg.dlg_invalid_color"] = "无效色号，请输入 #RRGGBB（如 #8CE8FF）或清空恢复默认。",
            ["lbl.dlg_text_color_slot"] = "台词字幕颜色",
            ["fmt.dlg_palette_preview"] = "字幕预览：「这是游戏内角色说话的字幕颜色效果」",
            ["lbl.dlg_vanilla_compare_hdr"] = "游戏原话（共 {0} 句）：",
            ["lbl.dlg_vanilla_missing"] = "游戏原话：当前游戏语言包中无此原版键名",
            ["lbl.dlg_custom_edit_hdr"] = "当前自定义台词（每行一句，留空保存将恢复原版）：",
            ["lbl.dlg_vanilla_edit_hdr"] = "当前使用游戏原版台词（修改下方并保存即可自定义）：",
            ["fmt.dlg_header_orig_suffix"] = "  | 原: {0}",
            ["btn.dlg_fill_vanilla"] = "填入原话",
            ["btn.dlg_orig_expand"] = "展开剩余 {0} 句原话",
            ["btn.dlg_orig_collapse"] = "收起原话（仅看前 {0} 句）",
        };

        private static readonly Dictionary<string, string> _en = new Dictionary<string, string>
        {
            ["sw.replace_menu_portrait"] = "Replace main menu & character select portraits (custom PNGs first)",
            ["sw.auto_gen_menu_portrait"] = "Auto-assemble 3-frame blinking main menu character from skin parts if no custom PNG",
            ["sw.auto_gen_select_portraits"] = "Auto-assemble all 3 character select slots & matching white outlines if no custom PNG",
            ["sw.replace_character_dialogue"] = "Replace in-game character voice subtitles & pause quotes from dialogue.json",
            ["sw.replace_wound_view"] = "Customize medical panel body silhouette, terminal colors & text colors",
            ["sw.auto_gen_wound_body"] = "Auto-generate vanilla-style white silhouette head & wings if no custom PNG",

            ["sec.menu_dialogue"] = "Menu Portrait & Voice Subtitles",
            ["status.menu_portrait_detected"] = "Menu Portrait (Menu/): Custom assets detected (PNG takes priority)",
            ["status.menu_portrait_auto"] = "Menu Portrait (Menu/): No custom PNG (auto-assembling from skin parts)",
            ["status.menu_portrait_missing"] = "Menu Portrait (Menu/): Not configured (vanilla)",
            ["status.dialogue_loaded"] = "Voice Subtitles (dialogue.json): {0} line keys, {1} pause quote groups",
            ["status.dialogue_missing"] = "Voice Subtitles (dialogue.json): Not configured (vanilla)",
            ["status.wound_view_loaded"] = "Medical Panel (WoundView/): {0} custom body sprites, terminal theme: {1}",
            ["status.wound_view_auto"] = "Medical Panel (WoundView/): Body {0}, terminal theme: {1}",
            ["status.wound_body_auto"] = "auto-generated (vanilla B&W mask)",
            ["status.wound_body_vanilla"] = "vanilla",
            ["status.wound_view_missing"] = "Medical Panel (WoundView/): Not configured (vanilla)",
            ["status.wound_theme_global"] = "Live in-game override",
            ["status.wound_theme_yes"] = "Skin config active",
            ["status.wound_theme_no"] = "Vanilla green",
            ["btn.export_dialogue_template"] = "Export dialogue template",
            ["btn.reload_menu_dialogue"] = "Reload portrait / dialogue / medical",
            ["btn.open_wound_panel_colors"] = "Edit medical panel colors →",
            ["msg.dialogue_template_exported"] = "Exported template to skin folder: {0} (rename to dialogue.json to apply)",
            ["msg.dialogue_template_failed"] = "Export failed: {0}",
            ["msg.menu_dialogue_reloaded"] = "Reloaded menu portrait, dialogue, and medical panel config",

            ["sec.wound_panel_colors"] = "Medical Panel Colors (Live)",
            ["btn.wound_rgb_expand"] = "RGB Sliders (Click to expand)",
            ["btn.wound_rgb_collapse"] = "RGB Sliders (Click to collapse)",
            ["btn.wound_palette_open"] = "Picker",
            ["fmt.wound_palette_editing"] = "RGB Color Picker · {0}",
            ["btn.wound_palette_close"] = "Close",
            ["hint.wound_palette_popup"] = "Drag title to move · ESC, click outside, or [×] to close",
            ["sw.wound_panel_colors_enable"] = "Enable custom medical terminal background, icon/line & text colors",
            ["preset.wound_vanilla"] = "Vanilla",
            ["preset.wound_glacier"] = "Glacier",
            ["preset.wound_amber"] = "Amber",
            ["preset.wound_sakura"] = "Sakura",
            ["preset.wound_cyber"] = "Cyber",
            ["preset.wound_crimson"] = "Crimson",
            ["preset.wound_mono"] = "Mono",
            ["lbl.wound_color_bg"] = "Panel BG",
            ["lbl.wound_color_accent"] = "Icons/Bars",
            ["lbl.wound_color_text"] = "Panel Text",
            ["lbl.wound_color_crit"] = "Crit Alert",
            ["btn.wound_panel_match_skin"] = "Match active skin",
            ["btn.wound_panel_reset"] = "Reset to vanilla",
            ["hint.wound_panel_colors"] = "Tip: Click the #RRGGBB Picker button to open the floating RGB color picker popup, or expand RGB Sliders for manual tuning. Center body stays in vanilla B&W/red injury style.",

            ["lbl.search"] = "Search:",
            ["lbl.acc_empty_badge"] = "[None]",
            ["fmt.acc_summary_badge"] = "[{0}/{1} enabled]",
            ["btn.filter_enabled_only"] = "Enabled only",
            ["btn.collapse_all_items"] = "Collapse all",
            ["fmt.search_match_count"] = "Showing {0} / {1}",
            ["msg.no_matching_accessories"] = "No matching accessories. Try another keyword or filter.",

            ["sec.dialogue_config"] = "Dialogue Config",
            ["fmt.dlg_summary_badge"] = "[{0} custom / {1} total]",
            ["lbl.dlg_mode"] = "Merge mode:",
            ["btn.dlg_mode_replace"] = "Replace",
            ["btn.dlg_mode_append"] = "Append",
            ["lbl.dlg_text_color"] = "Subtitle color:",
            ["btn.apply"] = "Apply",
            ["lbl.dlg_full_mouth"] = "Full-mouth:",
            ["lbl.dlg_underwater"] = "Underwater:",
            ["btn.dlg_save_chars"] = "Save chars",
            ["btn.dlg_filter_all"] = "All",
            ["btn.dlg_filter_custom"] = "Custom",
            ["btn.dlg_filter_lines"] = "Lines",
            ["btn.dlg_filter_pause"] = "Pause",
            ["btn.show_all_matches"] = "Show remaining {0}",
            ["btn.show_compact_matches"] = "Show top {0}",
            ["msg.no_matching_dialogue"] = "No matching dialogue entries. Search by key or line text.",
            ["tag.dlg_custom"] = "[Custom]",
            ["tag.dlg_vanilla"] = "[Vanilla]",
            ["scope.dlg_root"] = "General",
            ["scope.dlg_pause"] = "Pause",
            ["fmt.dlg_entry_meta"] = "Key: {0}  ·  Scope: {1}  ·  {2} active lines",
            ["btn.dlg_save_entry"] = "Save to dialogue.json",
            ["btn.dlg_revert_entry"] = "Revert",
            ["btn.dlg_restore_vanilla"] = "Restore vanilla",
            ["msg.dlg_saved_header"] = "Saved dialogue.json header settings.",
            ["msg.dlg_saved_entry"] = "Saved dialogue '{0}'.",
            ["msg.dlg_restored_entry"] = "Removed custom '{0}' and restored vanilla.",
            ["msg.dlg_saved_oversize"] = "Saved locally ({0} KiB), but exceeds the 512 KiB multiplayer sync limit; peers cannot sync it.",
            ["msg.dlg_save_failed"] = "Failed to save dialogue.json: {0}",
            ["msg.dlg_invalid_color"] = "Invalid color hex. Use #RRGGBB (e.g. #8CE8FF) or clear for default.",
            ["lbl.dlg_text_color_slot"] = "Subtitle Color",
            ["fmt.dlg_palette_preview"] = "Preview: \"In-game character subtitle color preview\"",
            ["lbl.dlg_vanilla_compare_hdr"] = "Original vanilla lines ({0}):",
            ["lbl.dlg_vanilla_missing"] = "Original vanilla lines: key not found in active game language",
            ["lbl.dlg_custom_edit_hdr"] = "Custom lines (one per row; save empty to restore vanilla):",
            ["lbl.dlg_vanilla_edit_hdr"] = "Using vanilla lines (edit below and save to customize):",
            ["fmt.dlg_header_orig_suffix"] = "  | Orig: {0}",
            ["btn.dlg_fill_vanilla"] = "Copy vanilla",
            ["btn.dlg_orig_expand"] = "Show {0} more original lines",
            ["btn.dlg_orig_collapse"] = "Collapse (first {0})",
        };

        private static Dictionary<string, string> _cachedDict;
        private static int _cachedFrame = -1;

        internal static IReadOnlyDictionary<string, string> ZhDict => _zh;
        internal static IReadOnlyDictionary<string, string> EnDict => _en;

        private static Dictionary<string, string> Current
        {
            get
            {
                int frame = Time.frameCount;
                if (_cachedDict != null && _cachedFrame == frame) return _cachedDict;
                _cachedDict = SkinSyncUiBridge.IsChineseLanguage() ? _zh : _en;
                _cachedFrame = frame;
                return _cachedDict;
            }
        }

        internal static void InvalidateCache()
        {
            _cachedDict = null;
            _cachedFrame = -1;
        }

        internal static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (Current.TryGetValue(key, out string v)) return v;
            return SkinSyncUiBridge.CoreT(key);
        }

        internal static string F(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }
    }
}
