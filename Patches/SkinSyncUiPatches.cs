using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SkinSyncExtra.Patches
{
    /// <summary>动态 Harmony 注入 SkinSyncWindow：叠加模态调色盘宿主层、CuSaveManager 窄栏适配、Settings 扩展与 Current 页签重构。</summary>
    internal static class SkinSyncUiPatches
    {
        private const float TitleBarHeight = 68f;
        private const float CloseBtnSize = 50f;
        private const float StatusBarHeight = 56f;
        private const float TabBarHeight = 48f;
        private const float RowMinHeight = 46f;
        private const float ControlHeight = 40f;
        private const float RowGap = 6f;

        internal static void Install(Harmony harmony)
        {
            Type winType = SkinSyncUiBridge.WindowType;
            if (winType == null)
            {
                ExtraLog.Error("SkinSyncUiPatches: 未找到 SkinSyncMod.SkinSyncWindow，UI 注入补丁未安装。");
                return;
            }

            PatchMethod(harmony, winType, "SnapshotLayoutState", new[] { typeof(bool) },
                prefix: null, postfix: nameof(SnapshotLayoutStatePostfix));

            PatchMethod(harmony, winType, "DrawContent", new[] { typeof(int) },
                prefix: nameof(DrawContentPrefix), postfix: null);

            PatchMethod(harmony, winType, "DrawEmbedded", Type.EmptyTypes,
                prefix: nameof(DrawEmbeddedPrefix), postfix: null);

            PatchMethod(harmony, winType, "ClosePanel", Type.EmptyTypes,
                prefix: null, postfix: nameof(ClosePanelPostfix));

            PatchMethod(harmony, winType, "DrawTabBar", Type.EmptyTypes,
                prefix: nameof(DrawTabBarPrefix), postfix: null);

            PatchMethod(harmony, winType, "DrawSwitch", new[] { typeof(string), typeof(bool) },
                prefix: nameof(DrawSwitchPrefix), postfix: null);

            PatchMethod(harmony, winType, "DrawSettingsTab", Type.EmptyTypes,
                prefix: nameof(DrawSettingsTabPrefix), postfix: null);

            PatchMethod(harmony, winType, "DrawCurrentTab", Type.EmptyTypes,
                prefix: nameof(DrawCurrentTabPrefix), postfix: null);
        }

        private static void PatchMethod(Harmony harmony, Type targetType, string methodName, Type[] argTypes, string prefix, string postfix)
        {
            MethodInfo target = AccessTools.Method(targetType, methodName, argTypes);
            if (target == null)
            {
                ExtraLog.Error($"SkinSyncUiPatches: 找不到目标方法 {targetType.Name}.{methodName}");
                return;
            }

            try
            {
                var pre = string.IsNullOrEmpty(prefix) ? null : new HarmonyMethod(typeof(SkinSyncUiPatches), prefix);
                var post = string.IsNullOrEmpty(postfix) ? null : new HarmonyMethod(typeof(SkinSyncUiPatches), postfix);
                harmony.Patch(target, prefix: pre, postfix: post);
            }
            catch (Exception ex)
            {
                ExtraLog.Error($"SkinSyncUiPatches: 注入 {targetType.Name}.{methodName} 失败：{ex}");
            }
        }

        // 将 CuSaveManager 嵌入模式默认外宽从 1140f 收敛到 760f，防止首帧窄栏溢出
        private static void SnapshotLayoutStatePostfix(object __instance, bool __0)
        {
            if (!__0) return;
            float measured = SkinSyncUiBridge.GetMeasuredEmbeddedW(__instance);
            if (measured <= 200f)
            {
                float narrowGrid = Mathf.Max(200f, ExtraUiController.EmbeddedDefaultOuterW - ExtraUiController.ScrollbarReserveW);
                SkinSyncUiBridge.SetLayoutGridWidth(__instance, narrowGrid);
            }
        }

        private static void ClosePanelPostfix(object __instance)
        {
            ExtraUiController.ForWindow(__instance)?.CloseWoundPalette();
        }

        private static bool DrawContentPrefix(object __instance)
        {
            var ctrl = ExtraUiController.ForWindow(__instance);
            if (ctrl == null) return true;

            // 先同步 Layout 阶段浮层开关快照并吞掉滚轮，保证开启/关闭切换帧内 Layout 与 Repaint 一致；
            // 始终由本前缀接管绘制并返回 false，避免旧版 SkinSync (<=1.2.12) 原方法体内并列 catch 被 HarmonyX 2.9.0 DMD 重写后误吞 ExitGUIException。
            ctrl.BeginPaletteFrameSnapshot();
            bool paletteActive = ctrl.IsPaletteDrawActive;

            try
            {
                SkinSyncUiBridge.SetDrawingEmbedded(__instance, false);
                SkinSyncUiBridge.SnapshotLayoutState(__instance, embedded: false);
                float winW = SkinSyncUiBridge.GetWinW(__instance);
                float winH = SkinSyncUiBridge.GetWinH(__instance);
                SkinSyncUiBridge.DrawBorder(new Rect(0f, 0f, winW, winH), 6f);

                bool prevEnabled = GUI.enabled;
                if (paletteActive) GUI.enabled = false;
                float scaleGroupLeftX = 0f;
                try
                {
                    float closeY = (TitleBarHeight - CloseBtnSize) * 0.5f;
                    var closeRect = new Rect(winW - CloseBtnSize - 14f, closeY, CloseBtnSize, CloseBtnSize);
                    scaleGroupLeftX = SkinSyncUiBridge.DrawTitleScaleGroup(__instance, closeRect.x - 14f);

                    float titleY = (TitleBarHeight - 52f) * 0.5f;
                    float titleW = Mathf.Max(160f, scaleGroupLeftX - 28f - 16f);
                    SkinSyncUiBridge.DrawShadowedTitle(
                        new Rect(28f, titleY, titleW, 52f),
                        SkinSyncUiBridge.CoreT("app.name"),
                        SkinSyncUiBridge.HeaderStyle);

                    if (GUI.Button(closeRect, GUIContent.none, SkinSyncUiBridge.ButtonStyle))
                    {
                        SkinSyncUiBridge.ClearTextFocus();
                        SkinSyncUiBridge.ClosePanel(__instance);
                        GUIUtility.ExitGUI();
                    }
                    SkinSyncUiBridge.DrawBorder(closeRect, 4f);
                    SkinSyncUiBridge.DrawCloseX(new Rect(closeRect.x + 13f, closeRect.y + 13f,
                        closeRect.width - 26f, closeRect.height - 26f), 5f);

                    SkinSyncUiBridge.DrawHLine(new Rect(0f, TitleBarHeight, winW, 4f));

                    float bodyTop = TitleBarHeight + 14f;
                    var bodyRect = new Rect(24f, bodyTop, winW - 48f, winH - bodyTop - StatusBarHeight - 8f);
                    GUILayout.BeginArea(bodyRect);
                    try
                    {
                        SkinSyncUiBridge.DrawTabbedView(__instance);
                    }
                    finally
                    {
                        GUILayout.EndArea();
                    }

                    SkinSyncUiBridge.DrawHLine(new Rect(0f, winH - StatusBarHeight, winW, 4f));
                    SkinSyncUiBridge.DrawStatusBar(__instance);
                }
                finally
                {
                    GUI.enabled = prevEnabled;
                }

                if (paletteActive)
                {
                    // 调色盘打开时不调用 GUI.DragWindow，防止主窗标题栏截走浮层顶栏的鼠标拖拽事件
                    ctrl.DrawWoundPaletteOverlay(new Rect(0f, 0f, winW, winH));
                }
                else
                {
                    // 拖拽区必须在缩放控件左边缘之前截止，防止覆盖缩放按钮与关闭按钮抢走点击事件
                    GUI.DragWindow(new Rect(0f, 0f, Mathf.Max(80f, scaleGroupLeftX - 8f), TitleBarHeight));
                }
            }
            catch (Exception ex)
            {
                if (ex is ExitGUIException) throw;
                ExtraLog.Warning($"SkinSyncUiPatches.DrawContent 异常：{ex}");
                ctrl.CloseWoundPalette();
                SkinSyncUiBridge.ClosePanel(__instance);
            }
            return false;
        }

        private static bool DrawEmbeddedPrefix(object __instance)
        {
            var ctrl = ExtraUiController.ForWindow(__instance);
            if (ctrl == null) return true;

            // 若玩家切走 CuSaveManager 页签或关闭宿主窗超过 5 帧，自动收起旧的调色盘弹窗
            if (ctrl.IsWoundPaletteOpen && Time.frameCount - ctrl.LastEmbeddedDrawFrame > 5)
            {
                ctrl.CloseWoundPalette();
            }

            SkinSyncUiBridge.SetDrawingEmbedded(__instance, true);
            ctrl.LastEmbeddedDrawFrame = Time.frameCount;
            SkinSyncUiBridge.SnapshotLayoutState(__instance, embedded: true);
            ctrl.BeginPaletteFrameSnapshot();
            SkinSyncUiBridge.PushSkin();
            try
            {
                bool prevEnabled = GUI.enabled;
                if (ctrl.IsPaletteDrawActive) GUI.enabled = false;
                GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                try
                {
                    SkinSyncUiBridge.DrawTabbedView(__instance);
                }
                finally
                {
                    GUILayout.EndVertical();
                    GUI.enabled = prevEnabled;
                }

                Rect outerRect = GUILayoutUtility.GetLastRect();
                if (Event.current != null && Event.current.type == EventType.Repaint)
                {
                    if (outerRect.width > 200f) SkinSyncUiBridge.SetMeasuredEmbeddedW(__instance, outerRect.width);
                    if (outerRect.height > 200f) ctrl.MeasuredEmbeddedOuterH = outerRect.height;
                }

                if (ctrl.IsPaletteDrawActive)
                {
                    float measuredW = SkinSyncUiBridge.GetMeasuredEmbeddedW(__instance);
                    float hostW = measuredW > 200f ? measuredW : ExtraUiController.EmbeddedDefaultOuterW;
                    float hostH = ctrl.MeasuredEmbeddedOuterH > 200f ? ctrl.MeasuredEmbeddedOuterH : 620f;
                    ctrl.DrawWoundPaletteOverlay(new Rect(0f, 0f, hostW, hostH));
                }
            }
            finally
            {
                SkinSyncUiBridge.SetDrawingEmbedded(__instance, false);
                SkinSyncUiBridge.PopSkin();
            }
            return false;
        }

        private static bool DrawTabBarPrefix(object __instance)
        {
            string[] tabKeys = SkinSyncUiBridge.TabKeys;
            int activeTab = SkinSyncUiBridge.GetTab(__instance);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < tabKeys.Length; i++)
            {
                if (i > 0) GUILayout.Space(8f);
                GUIStyle style = activeTab == i ? SkinSyncUiBridge.TabActiveStyle : SkinSyncUiBridge.TabStyle;
                string label = SkinSyncUiBridge.CoreT(tabKeys[i]);
                float tabW = SkinSyncUiBridge.CalcButtonWidth(style, label, 112f, 22f);
                if (GUILayout.Button(label, style, GUILayout.Width(tabW), GUILayout.Height(TabBarHeight)) && activeTab != i)
                {
                    SkinSyncUiBridge.ClearTextFocus();
                    SkinSyncUiBridge.FlushPendingTailSave(__instance);
                    SkinSyncUiBridge.SetTab(__instance, i);
                    SkinSyncUiBridge.SetTailResetConfirmUntil(__instance, 0f);
                    SkinSyncUiBridge.SetHasLayoutSnapshot(__instance, false);
                    SkinSyncUiBridge.CancelKeyCapture(__instance);
                    GUILayout.EndHorizontal();
                    GUIUtility.ExitGUI();
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            Rect lineRect = GUILayoutUtility.GetRect(1f, 2f, GUILayout.ExpandWidth(true));
            if (Event.current != null && Event.current.type == EventType.Repaint && lineRect.width > 200f)
            {
                if (SkinSyncUiBridge.GetDrawingEmbedded(__instance)) SkinSyncUiBridge.SetMeasuredEmbeddedW(__instance, lineRect.width);
                else SkinSyncUiBridge.SetMeasuredStandaloneW(__instance, lineRect.width);
            }
            SkinSyncUiBridge.DrawHLine(lineRect);
            return false;
        }

        private static bool DrawSwitchPrefix(string __0, bool __1, ref bool __result)
        {
            string onText = SkinSyncUiBridge.CoreT("sw.on");
            string offText = SkinSyncUiBridge.CoreT("sw.off");
            float btnW = Mathf.Max(
                SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, onText, 66f, 12f),
                SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, offText, 66f, 12f));
            const float gap = 6f;
            float groupW = btnW * 2f + gap;

            GUILayout.BeginHorizontal();
            // 显式指定 MinWidth(60f) 防止在 CuSaveManager 窄栏内标签拒绝换行撑宽整行
            GUILayout.Label(__0, SkinSyncUiBridge.RowLabelStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(RowMinHeight));
            GUILayout.Space(12f);

            Rect slot = SkinSyncUiBridge.ReserveVerticalCenterSlot(groupW, ControlHeight);
            bool result = __1;
            GUIStyle onStyle = __1 ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;
            GUIStyle offStyle = __1 ? SkinSyncUiBridge.ControlBtnStyle : SkinSyncUiBridge.ControlBtnActiveStyle;

            if (GUI.Button(new Rect(slot.x, slot.y, btnW, slot.height), onText, onStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                result = true;
            }
            if (GUI.Button(new Rect(slot.x + btnW + gap, slot.y, btnW, slot.height), offText, offStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                result = false;
            }
            GUILayout.EndHorizontal();
            __result = result;
            return false;
        }

        private static bool DrawSettingsTabPrefix(object __instance)
        {
            var extraCfg = SkinSyncExtraPlugin.Settings;
            var ctrl = ExtraUiController.ForWindow(__instance);
            if (extraCfg == null || ctrl == null || SkinSyncBridge.SkinSyncSettingsObj == null) return true;

            float contentW = SkinSyncUiBridge.GetScrollContentWidth(__instance);
            Vector2 scroll = SkinSyncUiBridge.BeginVerticalScroll(SkinSyncUiBridge.GetSettingsScroll(__instance));
            SkinSyncUiBridge.SetSettingsScroll(__instance, scroll);
            try
            {
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.MaxWidth(contentW));

                SkinSyncUiBridge.DrawSectionHeader(SkinSyncUiBridge.CoreT("sec.visual"), first: true);
                GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.tail_deform"), SkinSyncBridge.TailDeformEnabledEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.hide_game_wearables"), SkinSyncBridge.HideGameWearablesEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.require_equipment"), SkinSyncBridge.RequireEquipmentEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.render_custom_blood"), SkinSyncBridge.RenderCustomBloodEntry);
                GUILayout.Space(RowGap);

                // SkinSyncExtra 视觉扩展 6 开关
                DrawBoolConfigRow(ExtraI18n.T("sw.replace_menu_portrait"), extraCfg.ReplaceMenuPortrait);
                SkinSyncUiBridge.BeginSubBlock();
                bool prevMenu = GUI.enabled;
                GUI.enabled = prevMenu && extraCfg.ReplaceMenuPortrait.Value;
                DrawBoolConfigRow(ExtraI18n.T("sw.auto_gen_menu_portrait"), extraCfg.AutoGenerateMenuPortrait);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(ExtraI18n.T("sw.auto_gen_select_portraits"), extraCfg.AutoGenerateSelectPortraits);
                GUI.enabled = prevMenu;
                SkinSyncUiBridge.EndSubBlock();
                GUILayout.Space(RowGap);

                DrawBoolConfigRow(ExtraI18n.T("sw.replace_character_dialogue"), extraCfg.ReplaceCharacterDialogue);
                GUILayout.Space(RowGap);

                DrawBoolConfigRow(ExtraI18n.T("sw.replace_wound_view"), extraCfg.ReplaceWoundView);
                SkinSyncUiBridge.BeginSubBlock();
                bool prevWound = GUI.enabled;
                GUI.enabled = prevWound && extraCfg.ReplaceWoundView.Value;
                DrawBoolConfigRow(ExtraI18n.T("sw.auto_gen_wound_body"), extraCfg.AutoGenerateWoundViewBody);
                GUI.enabled = prevWound;
                SkinSyncUiBridge.EndSubBlock();
                GUILayout.Space(RowGap);

                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.vanilla_self"), SkinSyncBridge.VanillaSkinForSelfEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.vanilla_others"), SkinSyncBridge.VanillaSkinForOthersEntry);
                GUILayout.EndVertical();

                ctrl.DrawWoundPanelThemeSection();

                SkinSyncUiBridge.DrawSectionHeader(SkinSyncUiBridge.CoreT("sec.sync"));
                GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
                bool mpAvailable = SkinSyncBridge.IsMultiplayerSession;
                if (!mpAvailable)
                {
                    GUILayout.Label(SkinSyncUiBridge.CoreT("sync.no_together_hint"),
                        SkinSyncUiBridge.BodyTextStyle, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(40f));
                    GUILayout.Space(RowGap);
                }
                else if (!SkinSyncBridge.IsSessionRunning)
                {
                    GUILayout.Label(SkinSyncUiBridge.CoreT("sync.network_off_hint"),
                        SkinSyncUiBridge.BodyTextStyle, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(40f));
                    GUILayout.Space(RowGap);
                }

                bool prevEnabled = GUI.enabled;
                GUI.enabled = prevEnabled && mpAvailable;
                DrawNarrowSafeSyncModeRow();
                GUILayout.Space(RowGap);

                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.sync_accessories"), SkinSyncBridge.SyncAccessoriesEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.sync_tail"), SkinSyncBridge.SyncTailDeformEntry);
                GUILayout.Space(RowGap);
                var packSyncEntry = SkinSyncBridge.EnableSkinPackSyncEntry;
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.skin_pack_sync"), packSyncEntry);

                SkinSyncUiBridge.BeginSubBlock();
                bool prevPack = GUI.enabled;
                GUI.enabled = prevPack && (packSyncEntry != null && packSyncEntry.Value);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.skin_pack_persist"), SkinSyncBridge.SkinPackPersistOnDiskEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.allow_peers_persist"), SkinSyncBridge.AllowPeersPersistMyPackEntry);
                GUI.enabled = prevEnabled;
                SkinSyncUiBridge.EndSubBlock();
                GUILayout.EndVertical();

                SkinSyncUiBridge.DrawSectionHeader(SkinSyncUiBridge.CoreT("sec.hotkeys"));
                GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
                SkinSyncUiBridge.DrawHotkeyRow(__instance, SkinSyncUiBridge.CoreT("lbl.hotkey_toggle_panel"), SkinSyncBridge.TogglePanelHotkeyEntry, 0);
                SkinSyncUiBridge.DrawHotkeyRow(__instance, SkinSyncUiBridge.CoreT("lbl.hotkey_next_skin"), SkinSyncBridge.NextSkinHotkeyEntry, 1);
                SkinSyncUiBridge.DrawHotkeyRow(__instance, SkinSyncUiBridge.CoreT("lbl.hotkey_prev_skin"), SkinSyncBridge.PrevSkinHotkeyEntry, 2);
                SkinSyncUiBridge.DrawHotkeyRow(__instance, SkinSyncUiBridge.CoreT("lbl.hotkey_rescan"), SkinSyncBridge.RescanSkinsHotkeyEntry, 3);
                SkinSyncUiBridge.CaptureKeyDownIfNeeded(__instance);
                GUILayout.EndVertical();

                SkinSyncUiBridge.DrawPauseDialSection(__instance);

                SkinSyncUiBridge.DrawSectionHeader(SkinSyncUiBridge.CoreT("sec.misc"));
                GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.show_log_in_console"), SkinSyncBridge.ShowLogInConsoleEntry);
                GUILayout.Space(RowGap);
                DrawBoolConfigRow(SkinSyncUiBridge.CoreT("sw.accept_update_notice"), SkinSyncBridge.AcceptUpdateNoticeEntry);
                GUILayout.Space(RowGap);
                DrawNarrowSafeLanguageModeRow(SkinSyncUiBridge.CoreT("lbl.language"), SkinSyncBridge.PreferredLanguageEntry);
                GUILayout.EndVertical();

                GUILayout.Space(16f);
                GUILayout.EndVertical();
                GUILayout.Space(ExtraUiController.ScrollContentRightPad);
                GUILayout.EndHorizontal();
            }
            finally
            {
                GUILayout.EndScrollView();
            }
            return false;
        }

        private static void DrawBoolConfigRow(string label, BepInEx.Configuration.ConfigEntry<bool> entry)
        {
            if (entry == null) return;
            bool next = SkinSyncUiBridge.DrawSwitch(label, entry.Value);
            if (next != entry.Value) entry.Value = next;
        }

        // 与 v1.2.8 一致：补回 MinWidth(60f)，避免在 CuSaveManager 窄栏内长标签把按钮组挤出视野
        private static void DrawNarrowSafeSyncModeRow()
        {
            var syncEntry = SkinSyncBridge.SyncModeEntry;
            if (syncEntry == null) return;

            GUILayout.BeginHorizontal();
            GUILayout.Label(SkinSyncUiBridge.CoreT("lbl.sync_mode"), SkinSyncUiBridge.RowLabelStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(RowMinHeight));
            GUILayout.Space(12f);

            bool isOnEnter = !SkinSyncBridge.IsPassiveSyncMode;
            string enterLabel = SkinSyncUiBridge.CoreT("sync.mode_on_enter");
            string passiveLabel = SkinSyncUiBridge.CoreT("sync.mode_passive");
            GUIStyle enterStyle = isOnEnter ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;
            GUIStyle passiveStyle = !isOnEnter ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle;

            float enterW = SkinSyncUiBridge.CalcButtonWidth(enterStyle, enterLabel, 176f, 16f);
            float passiveW = SkinSyncUiBridge.CalcButtonWidth(passiveStyle, passiveLabel, 176f, 16f);
            Rect slot = SkinSyncUiBridge.ReserveVerticalCenterSlot(enterW + 8f + passiveW, ControlHeight);

            if (GUI.Button(new Rect(slot.x, slot.y, enterW, slot.height), enterLabel, enterStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                if (!isOnEnter) syncEntry.Value = "OnEnter";
            }
            if (GUI.Button(new Rect(slot.x + enterW + 8f, slot.y, passiveW, slot.height), passiveLabel, passiveStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                if (isOnEnter) syncEntry.Value = "Passive";
            }
            GUILayout.EndHorizontal();
        }

        private static void DrawNarrowSafeLanguageModeRow(string label, BepInEx.Configuration.ConfigEntry<string> entry)
        {
            if (entry == null) return;
            string raw = (entry.Value ?? "auto").Trim().ToLowerInvariant();
            string mode = raw == "zh" ? "zh" : (raw == "en" ? "en" : "auto");

            string autoText = SkinSyncUiBridge.CoreT("opt.language_auto");
            string zhText = SkinSyncUiBridge.CoreT("opt.language_zh");
            string enText = SkinSyncUiBridge.CoreT("opt.language_en");

            float autoW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, autoText, 136f, 16f);
            float zhW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, zhText, 96f, 16f);
            float enW = SkinSyncUiBridge.CalcButtonWidth(SkinSyncUiBridge.ControlBtnStyle, enText, 96f, 16f);
            const float gap = 6f;
            float totalW = autoW + zhW + enW + gap * 2f;

            GUILayout.BeginHorizontal();
            GUILayout.Label(label, SkinSyncUiBridge.RowLabelStyle,
                GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true), GUILayout.MinHeight(RowMinHeight));
            GUILayout.Space(12f);

            Rect slot = SkinSyncUiBridge.ReserveVerticalCenterSlot(totalW, ControlHeight);
            if (GUI.Button(new Rect(slot.x, slot.y, autoW, slot.height), autoText,
                mode == "auto" ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                entry.Value = "auto";
            }
            if (GUI.Button(new Rect(slot.x + autoW + gap, slot.y, zhW, slot.height), zhText,
                mode == "zh" ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                entry.Value = "zh";
            }
            if (GUI.Button(new Rect(slot.x + autoW + gap + zhW + gap, slot.y, enW, slot.height), enText,
                mode == "en" ? SkinSyncUiBridge.ControlBtnActiveStyle : SkinSyncUiBridge.ControlBtnStyle))
            {
                SkinSyncUiBridge.ClearTextFocus();
                entry.Value = "en";
            }
            GUILayout.EndHorizontal();
        }

        private static bool DrawCurrentTabPrefix(object __instance)
        {
            var ctrl = ExtraUiController.ForWindow(__instance);
            if (ctrl == null) return true;

            string currentSkin = SkinSyncUiBridge.GetCurrentSkin(__instance);
            float contentW = SkinSyncUiBridge.GetScrollContentWidth(__instance);
            SkinSyncUiBridge.DrawSectionHeader(string.IsNullOrEmpty(currentSkin)
                ? SkinSyncUiBridge.CoreT("status.no_skin")
                : SkinSyncUiBridge.CoreF("status.current_skin", currentSkin), first: true);

            Vector2 scroll = SkinSyncUiBridge.BeginVerticalScroll(SkinSyncUiBridge.GetAccessoriesScroll(__instance));
            SkinSyncUiBridge.SetAccessoriesScroll(__instance, scroll);
            // IMGUI 约定：ExitGUIException 需直接冒泡给 Unity 帧循环，禁止在 finally 中强行 End* 导致误弹内层布局组。
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.MaxWidth(contentW));
            if (string.IsNullOrEmpty(currentSkin))
            {
                GUILayout.BeginVertical(SkinSyncUiBridge.CardStyle);
                GUILayout.Label(SkinSyncUiBridge.CoreT("msg.no_skin_yet"),
                    SkinSyncUiBridge.BodyTextStyle, GUILayout.ExpandWidth(true), GUILayout.MinHeight(40f));
                GUILayout.EndVertical();
            }
            else
            {
                ctrl.DrawMenuAndDialogueSection(currentSkin);
                GUILayout.Space(RowGap);
                SkinSyncUiBridge.DrawTailGroup(__instance);
                GUILayout.Space(RowGap);
                ctrl.DrawAccessoriesMasterGroup(SkinSyncUiBridge.GetAccessoryRows(__instance));
                GUILayout.Space(RowGap);
                ctrl.DrawDialogueConfigGroup(currentSkin);
                GUILayout.Space(16f);
            }
            GUILayout.EndVertical();
            GUILayout.Space(ExtraUiController.ScrollContentRightPad);
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            return false;
        }
    }
}
