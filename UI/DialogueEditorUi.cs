using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkinSyncExtra
{
    internal sealed partial class ExtraUiController
    {
        private const int DialogueDefaultVisibleCap = 30;
        private const int VanillaPreviewLineCap = 6;
        private const float DialogueLocalTipDurationSec = 5f;

        private sealed class DialogueViewEntry
        {
            public string UniqueId;
            public DialogueConfigLoader.DialogueEntryScope Scope;
            public int CharType;
            public string LocaleCode;
            public string Key;
            public string ScopeBadge;
            public bool IsCustom;
            public bool IsPauseQuote;
            public List<string> Lines;
            public List<string> VanillaLines;
            public string PreviewLine;
            public string VanillaPreviewLine;
            public string SearchBlob;
        }

        private string _dlgSearchQuery = "";
        private string _dlgAppliedQuery = "";
        private int _dlgScopeFilter;
        private int _dlgAppliedScopeFilter;
        private bool _dlgShowAllMatches;
        private bool _dlgAppliedShowAll;
        private int _dlgCacheRev;
        private string _dlgCachedSkin = "";
        private string _dlgCachedLang = "";
        private int _dlgCachedRev = -1;
        private int _dlgCustomCount;
        private readonly List<DialogueViewEntry> _dlgEntries = new List<DialogueViewEntry>(128);
        private readonly Dictionary<string, string> _dlgEditBuffers = new Dictionary<string, string>(StringComparer.Ordinal);

        private DialogueConfigLoader.MergeMode _dlgMode = DialogueConfigLoader.MergeMode.Replace;
        private string _dlgColorHexBuf = "";
        private string _dlgFullMouthBuf = "";
        private string _dlgUnderwaterBuf = "";
        private string _dlgLocalTip = "";
        private float _dlgLocalTipUntil;
        private bool _dlgLocalTipVisible;

        internal void InvalidateDialogueEditorCache()
        {
            _dlgCacheRev++;
            _dlgEditBuffers.Clear();
        }

        internal void DrawDialogueConfigGroup(string currentSkin)
        {
            var expandedMap = GetCurrentExpanded();
            if (expandedMap == null) return;

            if (Event.current == null || Event.current.type == EventType.Layout)
            {
                EnsureDialogueEntriesCache(currentSkin);
                _dlgAppliedQuery = _dlgSearchQuery ?? "";
                _dlgAppliedScopeFilter = _dlgScopeFilter;
                _dlgAppliedShowAll = _dlgShowAllMatches;
                _dlgLocalTipVisible = !string.IsNullOrEmpty(_dlgLocalTip) && Time.unscaledTime < _dlgLocalTipUntil;
            }

            const string rootKey = "dialogue_root";
            if (!expandedMap.ContainsKey(rootKey)) expandedMap[rootKey] = false;
            bool expanded = expandedMap[rootKey];

            string badge = ExtraI18n.F("fmt.dlg_summary_badge", _dlgCustomCount, _dlgEntries.Count);
            string headerLabel = (expanded ? "▼  " : "▶  ") + ExtraI18n.T("sec.dialogue_config") + "    " + badge;

            if (GUILayout.Button(headerLabel, SkinSyncUiBridge.HeaderButtonStyle,
                GUILayout.ExpandWidth(true), GUILayout.Height(50f)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                expandedMap[rootKey] = !expanded;
                SetHasLayoutSnapshot(false);
                GUIUtility.ExitGUI();
            }
            if (!expanded) return;

            float cardInnerW = Mathf.Max(220f, GetScrollContentWidth() - 48f);
            GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);

            DrawDialogueHeaderControls(currentSkin, cardInnerW);
            GUILayout.Space(8f);
            SkinSyncUiBridge.DrawHLine(GUILayoutUtility.GetRect(1f, 2f, GUILayout.ExpandWidth(true)));
            GUILayout.Space(8f);

            DrawDialogueSearchAndFilters(cardInnerW);

            string[] tokens = SplitSearchTokens(_dlgAppliedQuery);
            var matched = new List<DialogueViewEntry>(_dlgEntries.Count);
            for (int i = 0; i < _dlgEntries.Count; i++)
            {
                var entry = _dlgEntries[i];
                if (!MatchesDialogueFilter(entry, _dlgAppliedScopeFilter)) continue;
                if (tokens.Length > 0 && !MatchesTokens(entry.SearchBlob, tokens)) continue;
                matched.Add(entry);
            }

            GUILayout.Space(6f);
            DrawDialogueMatchStatusRow(matched.Count, _dlgEntries.Count);

            if (_dlgLocalTipVisible)
            {
                GUILayout.Space(4f);
                GUILayout.Label(_dlgLocalTip, ExtraStyles.MutedWrapStyle,
                    GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
            }

            GUILayout.Space(6f);
            if (matched.Count == 0)
            {
                GUILayout.Label(ExtraI18n.T("msg.no_matching_dialogue"),
                    ExtraStyles.MutedWrapStyle, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
            }
            else
            {
                int visibleCount = _dlgAppliedShowAll
                    ? matched.Count
                    : Mathf.Min(matched.Count, DialogueDefaultVisibleCap);
                for (int i = 0; i < visibleCount; i++)
                {
                    DrawDialogueEntryGroup(currentSkin, matched[i], cardInnerW);
                    if (i + 1 < visibleCount) GUILayout.Space(RowGap);
                }

                if (matched.Count > DialogueDefaultVisibleCap)
                {
                    GUILayout.Space(8f);
                    string moreLbl = _dlgAppliedShowAll
                        ? ExtraI18n.F("btn.show_compact_matches", DialogueDefaultVisibleCap)
                        : ExtraI18n.F("btn.show_all_matches", matched.Count - visibleCount);
                    float moreW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, moreLbl, 150f, 20f));
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button(moreLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(moreW), GUILayout.Height(ControlHeight)))
                    {
                        SkinSyncUiBridge.ClearTextFocus();
                        _dlgShowAllMatches = !_dlgShowAllMatches;
                    }
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndVertical();
        }

        private void DrawDialogueHeaderControls(string currentSkin, float cardInnerW)
        {
            string modeLbl = ExtraI18n.T("lbl.dlg_mode");
            float modeLblW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.RowLabelStyle, modeLbl, 88f, 8f);
            string repLbl = ExtraI18n.T("btn.dlg_mode_replace");
            string appLbl = ExtraI18n.T("btn.dlg_mode_append");
            GUIStyle repStyle = _dlgMode == DialogueConfigLoader.MergeMode.Replace
                ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;
            GUIStyle appStyle = _dlgMode == DialogueConfigLoader.MergeMode.Append
                ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;
            float repW = SkinSyncUiBridge.CalcButtonWidth(repStyle, repLbl, 118f, 16f);
            float appW = SkinSyncUiBridge.CalcButtonWidth(appStyle, appLbl, 118f, 16f);

            GUILayout.BeginHorizontal();
            GUILayout.Label(modeLbl, SkinSyncUiBridge.RowLabelStyle, GUILayout.Width(modeLblW), GUILayout.Height(ControlHeight));
            GUILayout.Space(6f);
            if (GUILayout.Button(repLbl, repStyle, GUILayout.Width(repW), GUILayout.Height(ControlHeight))
                && _dlgMode != DialogueConfigLoader.MergeMode.Replace)
            {
                SkinSyncUiBridge.ClearTextFocus();
                _dlgMode = DialogueConfigLoader.MergeMode.Replace;
                SaveDialogueHeader(currentSkin);
            }
            GUILayout.Space(6f);
            if (GUILayout.Button(appLbl, appStyle, GUILayout.Width(appW), GUILayout.Height(ControlHeight))
                && _dlgMode != DialogueConfigLoader.MergeMode.Append)
            {
                SkinSyncUiBridge.ClearTextFocus();
                _dlgMode = DialogueConfigLoader.MergeMode.Append;
                SaveDialogueHeader(currentSkin);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            string colLbl = ExtraI18n.T("lbl.dlg_text_color");
            float colLblW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.RowLabelStyle, colLbl, 88f, 8f);
            string pickerLbl = "    " + ExtraI18n.T("btn.wound_palette_open");
            bool dlgPickerOpen = _woundPaletteOpen && _paletteTarget == PaletteTargetKind.DialogueTextColor;
            GUIStyle pickerStyle = dlgPickerOpen ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ButtonStyle;
            float pickerW = SkinSyncUiBridge.CalcButtonWidth(pickerStyle, pickerLbl, 108f, 18f);
            string applyLbl = ExtraI18n.T("btn.apply");
            string clearLbl = ExtraI18n.T("btn.clear");
            float applyW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, applyLbl, 70f, 16f);
            float clearW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, clearLbl, 70f, 16f);
            const float hexInputW = 122f;
            bool splitColorActions = cardInnerW < colLblW + pickerW + hexInputW + applyW + clearW + 32f;

            GUILayout.BeginHorizontal();
            GUILayout.Label(colLbl, SkinSyncUiBridge.RowLabelStyle, GUILayout.Width(colLblW), GUILayout.Height(ControlHeight));
            GUILayout.Space(6f);
            Rect pickerSlot = GUILayoutUtility.GetRect(pickerW, ControlHeight, GUILayout.Width(pickerW), GUILayout.Height(ControlHeight));
            if (GUI.Button(pickerSlot, pickerLbl, pickerStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                if (dlgPickerOpen) CloseWoundPalette();
                else OpenDialogueColorPalette(currentSkin);
            }
            Color swColor = DialogueConfigLoader.ParseHexColor(_dlgColorHexBuf) ?? Color.white;
            DrawColorSwatch(new Rect(pickerSlot.x + 10f, pickerSlot.y + (pickerSlot.height - 16f) * 0.5f, 16f, 16f), swColor);

            GUILayout.Space(6f);
            _dlgColorHexBuf = GUILayout.TextField(
                _dlgColorHexBuf ?? "",
                9,
                GUI.skin.textField,
                GUILayout.Width(hexInputW),
                GUILayout.Height(ControlHeight));

            if (splitColorActions)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                GUILayout.Space(colLblW + 6f);
            }
            else
            {
                GUILayout.Space(6f);
            }

            if (GUILayout.Button(applyLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(applyW), GUILayout.Height(ControlHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                string trimmed = (_dlgColorHexBuf ?? "").Trim();
                if (!string.IsNullOrEmpty(trimmed) && !DialogueConfigLoader.ParseHexColor(trimmed).HasValue)
                {
                    SetDialogueLocalTip(ExtraI18n.T("msg.dlg_invalid_color"));
                }
                else
                {
                    SaveDialogueHeader(currentSkin);
                }
            }
            GUILayout.Space(6f);
            if (GUILayout.Button(clearLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(clearW), GUILayout.Height(ControlHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                _dlgColorHexBuf = "";
                SaveDialogueHeader(currentSkin);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            string fmLbl = ExtraI18n.T("lbl.dlg_full_mouth");
            string uwLbl = ExtraI18n.T("lbl.dlg_underwater");
            string saveCharsLbl = ExtraI18n.T("btn.dlg_save_chars");
            float fmLblW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.RowLabelStyle, fmLbl, 88f, 6f);
            float uwLblW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.RowLabelStyle, uwLbl, 88f, 6f);
            float saveW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, saveCharsLbl, 96f, 16f);
            const float charInputW = 128f;
            bool splitChars = cardInnerW < fmLblW + uwLblW + saveW + charInputW * 2f + 28f;

            GUILayout.BeginHorizontal();
            GUILayout.Label(fmLbl, SkinSyncUiBridge.RowLabelStyle, GUILayout.Width(fmLblW), GUILayout.Height(ControlHeight));
            GUILayout.Space(4f);
            _dlgFullMouthBuf = GUILayout.TextField(_dlgFullMouthBuf ?? "", 24, GUI.skin.textField, GUILayout.Width(charInputW), GUILayout.Height(ControlHeight));
            if (splitChars)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
            }
            else
            {
                GUILayout.Space(10f);
            }
            GUILayout.Label(uwLbl, SkinSyncUiBridge.RowLabelStyle, GUILayout.Width(uwLblW), GUILayout.Height(ControlHeight));
            GUILayout.Space(4f);
            _dlgUnderwaterBuf = GUILayout.TextField(_dlgUnderwaterBuf ?? "", 24, GUI.skin.textField, GUILayout.Width(charInputW), GUILayout.Height(ControlHeight));
            GUILayout.Space(8f);
            if (GUILayout.Button(saveCharsLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(saveW), GUILayout.Height(ControlHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                SaveDialogueHeader(currentSkin);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawDialogueSearchAndFilters(float cardInnerW)
        {
            string searchLbl = ExtraI18n.T("lbl.search");
            float lblW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.RowLabelStyle, searchLbl, 56f, 8f);
            string clearLbl = ExtraI18n.T("btn.clear");
            float clearW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, clearLbl, 72f, 14f);
            bool hasQuery = !string.IsNullOrEmpty(_dlgAppliedQuery);

            GUILayout.BeginHorizontal();
            GUILayout.Label(searchLbl, SkinSyncUiBridge.RowLabelStyle, GUILayout.Width(lblW), GUILayout.Height(ControlHeight));
            GUILayout.Space(6f);
            _dlgSearchQuery = GUILayout.TextField(
                _dlgSearchQuery ?? "",
                GUI.skin.textField,
                GUILayout.MinWidth(120f),
                GUILayout.ExpandWidth(true),
                GUILayout.Height(ControlHeight));
            if (hasQuery)
            {
                GUILayout.Space(6f);
                if (GUILayout.Button(clearLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(clearW), GUILayout.Height(ControlHeight)))
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    _dlgSearchQuery = "";
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            string[] filterKeys =
            {
                "btn.dlg_filter_all",
                "btn.dlg_filter_custom",
                "btn.dlg_filter_lines",
                "btn.dlg_filter_pause",
            };
            const float gap = 6f;
            float used = 0f;
            int rowCount = 0;

            GUILayout.BeginHorizontal();
            for (int i = 0; i < filterKeys.Length; i++)
            {
                string label = ExtraI18n.T(filterKeys[i]);
                GUIStyle style = _dlgScopeFilter == i ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;
                float w = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(style, label, 84f, 16f));
                if (rowCount > 0 && used + gap + w > cardInnerW)
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.Space(6f);
                    GUILayout.BeginHorizontal();
                    used = 0f;
                    rowCount = 0;
                }
                if (rowCount > 0)
                {
                    GUILayout.Space(gap);
                    used += gap;
                }
                if (GUILayout.Button(label, style, GUILayout.Width(w), GUILayout.Height(36f)))
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    _dlgScopeFilter = i;
                    _dlgShowAllMatches = false;
                }
                used += w;
                rowCount++;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawDialogueMatchStatusRow(int matchedCount, int totalCount)
        {
            string collapseLbl = ExtraI18n.T("btn.collapse_all_items");
            float collapseW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, collapseLbl, 96f, 16f);

            GUILayout.BeginHorizontal();
            GUILayout.Label(
                ExtraI18n.F("fmt.search_match_count", matchedCount, totalCount),
                SkinSyncUiBridge.MutedLabelStyle,
                GUILayout.MinWidth(60f),
                GUILayout.ExpandWidth(true),
                GUILayout.Height(34f));
            GUILayout.Space(8f);
            if (GUILayout.Button(collapseLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(collapseW), GUILayout.Height(34f)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                CollapseExpandedByPrefix("dlg:");
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawDialogueEntryGroup(string currentSkin, DialogueViewEntry entry, float cardInnerW)
        {
            var expandedMap = GetCurrentExpanded();
            if (expandedMap == null) return;

            string expandKey = "dlg:" + entry.UniqueId;
            if (!expandedMap.ContainsKey(expandKey)) expandedMap[expandKey] = false;
            bool expanded = expandedMap[expandKey];

            string tag = ExtraI18n.T(entry.IsCustom ? "tag.dlg_custom" : "tag.dlg_vanilla");
            string origSuffix = entry.IsCustom && !string.IsNullOrEmpty(entry.VanillaPreviewLine)
                ? ExtraI18n.F("fmt.dlg_header_orig_suffix", entry.VanillaPreviewLine)
                : "";
            string header = (expanded ? "▼  " : "▶  ")
                + tag + " [" + entry.ScopeBadge + "] " + entry.Key
                + " (" + entry.Lines.Count + ")  " + entry.PreviewLine + origSuffix;

            if (GUILayout.Button(header, SkinSyncUiBridge.HeaderButtonStyle,
                GUILayout.ExpandWidth(true), GUILayout.Height(46f)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                expandedMap[expandKey] = !expanded;
                if (!expanded && !_dlgEditBuffers.ContainsKey(entry.UniqueId))
                {
                    _dlgEditBuffers[entry.UniqueId] = string.Join("\n", entry.Lines);
                }
                GUIUtility.ExitGUI();
            }
            if (!expanded) return;

            if (!_dlgEditBuffers.TryGetValue(entry.UniqueId, out string editText))
            {
                editText = string.Join("\n", entry.Lines);
                _dlgEditBuffers[entry.UniqueId] = editText;
            }

            GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
            GUILayout.Label(
                ExtraI18n.F("fmt.dlg_entry_meta", entry.Key, entry.ScopeBadge, entry.Lines.Count),
                ExtraStyles.MutedWrapStyle,
                GUILayout.MinWidth(60f),
                GUILayout.ExpandWidth(true));

            if (entry.IsCustom)
            {
                GUILayout.Space(4f);
                DrawDialogueVanillaCompareBox(entry, cardInnerW);
                GUILayout.Space(6f);
                GUILayout.Label(
                    ExtraI18n.T("lbl.dlg_custom_edit_hdr"),
                    SkinSyncUiBridge.RowLabelStyle,
                    GUILayout.MinWidth(60f),
                    GUILayout.ExpandWidth(true));
            }
            else
            {
                GUILayout.Space(4f);
                GUILayout.Label(
                    ExtraI18n.T("lbl.dlg_vanilla_edit_hdr"),
                    ExtraStyles.MutedWrapStyle,
                    GUILayout.MinWidth(60f),
                    GUILayout.ExpandWidth(true));
            }

            GUILayout.Space(4f);
            int rowLines = Mathf.Max(2, CountTextLines(editText));
            float areaH = Mathf.Clamp(rowLines * 24f + 26f, 76f, 220f);
            string nextText = GUILayout.TextArea(
                editText,
                ExtraStyles.TextAreaStyle,
                GUILayout.ExpandWidth(true),
                GUILayout.Height(areaH));
            if (!string.Equals(nextText, editText, StringComparison.Ordinal))
            {
                _dlgEditBuffers[entry.UniqueId] = nextText;
            }

            GUILayout.Space(6f);
            DrawDialogueEntryActions(currentSkin, entry, cardInnerW);
            GUILayout.EndVertical();
        }

        private void DrawDialogueVanillaCompareBox(DialogueViewEntry entry, float cardInnerW)
        {
            var expandedMap = GetCurrentExpanded();
            GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
            if (entry.VanillaLines == null || entry.VanillaLines.Count == 0)
            {
                GUILayout.Label(
                    ExtraI18n.T("lbl.dlg_vanilla_missing"),
                    ExtraStyles.MutedWrapStyle,
                    GUILayout.MinWidth(60f),
                    GUILayout.ExpandWidth(true));
                GUILayout.EndVertical();
                return;
            }

            int totalOrig = entry.VanillaLines.Count;
            GUILayout.Label(
                ExtraI18n.F("lbl.dlg_vanilla_compare_hdr", totalOrig),
                SkinSyncUiBridge.RowLabelStyle,
                GUILayout.MinWidth(60f),
                GUILayout.ExpandWidth(true));
            GUILayout.Space(2f);

            string origKey = "dlg_orig:" + entry.UniqueId;
            if (expandedMap != null && !expandedMap.ContainsKey(origKey)) expandedMap[origKey] = false;
            bool showAll = totalOrig <= VanillaPreviewLineCap || (expandedMap != null && expandedMap[origKey]);
            int visibleOrig = showAll ? totalOrig : VanillaPreviewLineCap;

            for (int i = 0; i < visibleOrig; i++)
            {
                string lineText = totalOrig > 1
                    ? (i + 1) + ". " + entry.VanillaLines[i]
                    : entry.VanillaLines[i];
                GUILayout.Label(
                    lineText,
                    ExtraStyles.MutedWrapStyle,
                    GUILayout.MinWidth(60f),
                    GUILayout.ExpandWidth(true));
            }

            if (totalOrig > VanillaPreviewLineCap)
            {
                GUILayout.Space(4f);
                string toggleLbl = showAll
                    ? ExtraI18n.F("btn.dlg_orig_collapse", VanillaPreviewLineCap)
                    : ExtraI18n.F("btn.dlg_orig_expand", totalOrig - visibleOrig);
                float toggleW = Mathf.Min(Mathf.Max(140f, cardInnerW - 32f),
                    SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, toggleLbl, 148f, 18f));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(toggleLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(toggleW), GUILayout.Height(34f)))
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    if (expandedMap != null) expandedMap[origKey] = !showAll;
                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                    GUIUtility.ExitGUI();
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
        }

        private void DrawDialogueEntryActions(string currentSkin, DialogueViewEntry entry, float cardInnerW)
        {
            string saveLbl = ExtraI18n.T("btn.dlg_save_entry");
            string revertLbl = ExtraI18n.T("btn.dlg_revert_entry");
            string restoreLbl = ExtraI18n.T("btn.dlg_restore_vanilla");
            float saveW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ButtonStyle, saveLbl, 148f, 18f));
            float revertW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, revertLbl, 88f, 16f));
            float restoreW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, restoreLbl, 96f, 16f));

            const float gap = 8f;
            float used = 0f;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(saveLbl, SkinSyncUiBridge.ButtonStyle, GUILayout.Width(saveW), GUILayout.Height(ControlHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                SaveDialogueEntry(currentSkin, entry, _dlgEditBuffers[entry.UniqueId]);
            }
            used += saveW;

            if (used + gap + revertW > cardInnerW)
            {
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                used = 0f;
            }
            else
            {
                GUILayout.Space(gap);
                used += gap;
            }

            if (GUILayout.Button(revertLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(revertW), GUILayout.Height(ControlHeight)))
            {
                SkinSyncUiBridge.ClearTextFocus();
                _dlgEditBuffers[entry.UniqueId] = string.Join("\n", entry.Lines);
            }
            used += revertW;

            if (entry.IsCustom && entry.VanillaLines != null && entry.VanillaLines.Count > 0)
            {
                string fillLbl = ExtraI18n.T("btn.dlg_fill_vanilla");
                float fillW = Mathf.Min(cardInnerW, SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, fillLbl, 88f, 16f));
                if (used + gap + fillW > cardInnerW)
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.Space(6f);
                    GUILayout.BeginHorizontal();
                    used = 0f;
                }
                else
                {
                    GUILayout.Space(gap);
                    used += gap;
                }

                if (GUILayout.Button(fillLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(fillW), GUILayout.Height(ControlHeight)))
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    _dlgEditBuffers[entry.UniqueId] = string.Join("\n", entry.VanillaLines);
                }
                used += fillW;
            }

            if (entry.IsCustom)
            {
                if (used + gap + restoreW > cardInnerW)
                {
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.Space(6f);
                    GUILayout.BeginHorizontal();
                }
                else
                {
                    GUILayout.Space(gap);
                }

                if (GUILayout.Button(restoreLbl, SkinSyncUiBridge.ControlBtnStyle, GUILayout.Width(restoreW), GUILayout.Height(ControlHeight)))
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    SaveDialogueEntry(currentSkin, entry, "");
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }
}
