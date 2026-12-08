using UnityEngine;

namespace SkinSyncExtra
{
    internal sealed partial class ExtraUiController
    {
        private const float DialogueTipDurationSec = 6f;

        private string _dialogueTip;
        private float _dialogueTipUntil;
        private bool _dialogueTipVisible;

        internal void DrawMenuAndDialogueSection(string currentSkin)
        {
            var cfg = SkinSyncExtraPlugin.Settings;
            if (cfg == null) return;

            // 仅在 Layout 阶段更新提示可见态，确保同帧 Layout 与 Repaint 控件数量一致
            if (Event.current == null || Event.current.type == EventType.Layout)
            {
                _dialogueTipVisible = !string.IsNullOrEmpty(_dialogueTip) && Time.unscaledTime < _dialogueTipUntil;
            }

            SkinSyncUiBridge.DrawSectionHeader(ExtraI18n.T("sec.menu_dialogue"));
            GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);

            bool hasMenu = MenuPortraitConfigLoader.HasMenuAssets(currentSkin);
            bool autoMenuOn = cfg.ReplaceMenuPortrait.Value
                && (cfg.AutoGenerateMenuPortrait.Value || cfg.AutoGenerateSelectPortraits.Value);
            string menuStatus = hasMenu
                ? ExtraI18n.T("status.menu_portrait_detected")
                : (autoMenuOn
                    ? ExtraI18n.T("status.menu_portrait_auto")
                    : ExtraI18n.T("status.menu_portrait_missing"));
            GUILayout.Label(menuStatus, SkinSyncUiBridge.BodyTextStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(38f));

            GUILayout.Space(RowGap);

            var dlgCfg = DialogueConfigLoader.Load(currentSkin);
            int keyCount = dlgCfg != null ? dlgCfg.CountConfiguredLineKeys() : 0;
            int pauseCount = dlgCfg != null
                ? ((dlgCfg.PauseQuotes?.Count ?? 0) + (dlgCfg.PauseQuotesLocales?.Count ?? 0))
                : 0;
            string dlgStatus = dlgCfg != null
                ? ExtraI18n.F("status.dialogue_loaded", keyCount, pauseCount)
                : ExtraI18n.T("status.dialogue_missing");
            GUILayout.Label(dlgStatus, SkinSyncUiBridge.BodyTextStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(38f));

            GUILayout.Space(RowGap);

            WoundViewExtraAttacher.DescribeSkinAssets(currentSkin, out int woundSprites, out bool hasWoundTheme);
            bool globalPanelColor = cfg.WoundPanelColorEnabled.Value;
            bool autoWoundOn = cfg.ReplaceWoundView.Value && cfg.AutoGenerateWoundViewBody.Value;
            string panelColorState = globalPanelColor
                ? ExtraI18n.T("status.wound_theme_global")
                : ExtraI18n.T(hasWoundTheme ? "status.wound_theme_yes" : "status.wound_theme_no");
            string woundStatus = woundSprites > 0
                ? ExtraI18n.F("status.wound_view_loaded", woundSprites, panelColorState)
                : (autoWoundOn || globalPanelColor || hasWoundTheme
                    ? ExtraI18n.F("status.wound_view_auto",
                        ExtraI18n.T(autoWoundOn ? "status.wound_body_auto" : "status.wound_body_vanilla"),
                        panelColorState)
                    : ExtraI18n.T("status.wound_view_missing"));
            GUILayout.Label(woundStatus, SkinSyncUiBridge.BodyTextStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(38f));

            float cardInnerW = Mathf.Max(220f, GetScrollContentWidth() - 48f);
            string exportLabel = ExtraI18n.T("btn.export_dialogue_template");
            float exportW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ButtonStyle, exportLabel, 170f, 22f));
            string reloadLabel = ExtraI18n.T("btn.reload_menu_dialogue");
            float reloadW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ButtonStyle, reloadLabel, 170f, 22f));
            string panelColorBtn = ExtraI18n.T("btn.open_wound_panel_colors");
            float panelColorW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ButtonStyle, panelColorBtn, 160f, 22f));

            const float btnGap = 10f;
            float rowUsed = 0f;

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();

            if (GUILayout.Button(exportLabel, SkinSyncUiBridge.ButtonStyle,
                GUILayout.Width(exportW), GUILayout.Height(ButtonHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                if (DialogueConfigLoader.ExportTemplateForSkin(currentSkin, out string outPath, out string err))
                {
                    ExtraLog.Info($"已导出台词模板：{outPath}");
                    SetDialogueTip(ExtraI18n.F("msg.dialogue_template_exported", DialogueConfigLoader.TemplateFileName));
                }
                else
                {
                    ExtraLog.Warning($"导出台词模板失败：{err}");
                    SetDialogueTip(ExtraI18n.F("msg.dialogue_template_failed", err));
                }
            }
            rowUsed += exportW;

            if (rowUsed + btnGap + reloadW > cardInnerW)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                rowUsed = 0f;
            }
            else
            {
                GUILayout.Space(btnGap);
                rowUsed += btnGap;
            }

            if (GUILayout.Button(reloadLabel, SkinSyncUiBridge.ButtonStyle,
                GUILayout.Width(reloadW), GUILayout.Height(ButtonHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                SkinSyncBridge.InvalidateSkinPath(currentSkin);
                SkinPaletteExtractor.Invalidate(currentSkin);
                MenuPortraitAttacher.RefreshCurrentScene(clearCaches: true);
                DialogueResolver.InvalidateAndRefresh(clearConfigCache: true);
                SkinSyncBridge.WoundViewInvalidate(currentSkin);
                SkinSyncBridge.WoundViewRefreshAll();
                SkinSyncBridge.BroadcastLocalSkinContentUpdated(currentSkin);
                InvalidateDialogueEditorCache();
                SetDialogueTip(ExtraI18n.T("msg.menu_dialogue_reloaded"));
            }
            rowUsed += reloadW;

            if (rowUsed + btnGap + panelColorW > cardInnerW)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
            }
            else
            {
                GUILayout.Space(btnGap);
            }

            if (GUILayout.Button(panelColorBtn, SkinSyncUiBridge.ButtonStyle,
                GUILayout.Width(panelColorW), GUILayout.Height(ButtonHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                SetTab(0);
                OpenWoundPalette(_woundColorSlot);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (_dialogueTipVisible)
            {
                GUILayout.Space(6f);
                GUILayout.Label(_dialogueTip, ExtraStyles.MutedWrapStyle,
                    GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
            }

            GUILayout.EndVertical();
        }

        private void SetDialogueTip(string text)
        {
            _dialogueTip = text;
            _dialogueTipUntil = Time.unscaledTime + DialogueTipDurationSec;
        }
    }
}
