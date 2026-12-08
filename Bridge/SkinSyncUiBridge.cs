using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using BepInEx.Configuration;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>集中解析并封装对 SkinSyncWindow / BlackWhiteSkin / SkinSyncI18n 的所有 UI 反射调用，保持面板视觉与交互完全原生。</summary>
    internal static class SkinSyncUiBridge
    {
        internal struct AccessoryRowView
        {
            public object RawBox;
            public string Id;
            public bool Enabled;
            public string RequireSlot;
        }

        internal static Type WindowType { get; private set; }
        internal static Type AccessoryRowType { get; private set; }
        internal static Type BlackWhiteSkinType { get; private set; }
        internal static Type I18nType { get; private set; }

        // BlackWhiteSkin 样式与绘制方法
        private static FieldInfo _bwSkinField;
        private static MethodInfo _bwPushMethod;
        private static MethodInfo _bwPopMethod;
        private static MethodInfo _bwDrawBorderMethod;
        private static MethodInfo _bwDrawHLineMethod;
        private static MethodInfo _bwDrawCloseXMethod;

        private static PropertyInfo _bwHeaderStyleProp;
        private static PropertyInfo _bwSectionHeaderStyleProp;
        private static PropertyInfo _bwHeaderButtonStyleProp;
        private static PropertyInfo _bwTabStyleProp;
        private static PropertyInfo _bwTabActiveStyleProp;
        private static PropertyInfo _bwButtonStyleProp;
        private static PropertyInfo _bwControlBtnStyleProp;
        private static PropertyInfo _bwControlBtnActiveStyleProp;
        private static PropertyInfo _bwCardStyleProp;
        private static PropertyInfo _bwRowLabelStyleProp;
        private static PropertyInfo _bwSingleLineLabelStyleProp;
        private static PropertyInfo _bwBodyTextStyleProp;
        private static PropertyInfo _bwMutedLabelStyleProp;
        private static PropertyInfo _bwValueBoxStyleProp;
        private static PropertyInfo _bwSliderTrackStyleProp;
        private static PropertyInfo _bwSliderThumbStyleProp;

        // SkinSyncI18n 方法
        private static MethodInfo _i18nTMethod;
        private static MethodInfo _i18nFMethod;
        private static MethodInfo _i18nLocalizeWearSlotMethod;
        private static MethodInfo _i18nIsChineseMethod;

        // SkinSyncWindow 静态/实例成员
        private static FieldInfo _winTabKeysField;
        private static FieldInfo _winGetCurrentSkinField;
        private static FieldInfo _winGetAccessoriesField;
        private static FieldInfo _winTabField;
        private static FieldInfo _winSettingsScrollField;
        private static FieldInfo _winAccessoriesScrollField;
        private static FieldInfo _winCurrentExpandedField;
        private static FieldInfo _winDrawingEmbeddedField;
        private static FieldInfo _winMeasuredStandaloneWField;
        private static FieldInfo _winMeasuredEmbeddedWField;
        private static FieldInfo _winLayoutGridWField;
        private static FieldInfo _winHasLayoutSnapshotField;
        private static FieldInfo _winTailResetUntilField;
        private static FieldInfo _winWinWField;
        private static FieldInfo _winWinHField;
        private static FieldInfo _winCapPanelField;
        private static FieldInfo _winCapNextField;
        private static FieldInfo _winCapPrevField;
        private static FieldInfo _winCapRescanField;

        private static MethodInfo _winSnapshotLayoutMethod;
        private static MethodInfo _winClearTextFocusMethod;
        private static MethodInfo _winCalcButtonWidthMethod;
        private static MethodInfo _winReserveVerticalCenterSlotMethod;
        private static MethodInfo _winDrawSectionHeaderMethod;
        private static MethodInfo _winBeginSubBlockMethod;
        private static MethodInfo _winEndSubBlockMethod;
        private static MethodInfo _winBeginVerticalScrollMethod;
        private static MethodInfo _winFlushPendingTailSaveMethod;
        private static MethodInfo _winCancelKeyCaptureMethod;
        private static MethodInfo _winDrawSwitchMethod;
        private static MethodInfo _winDrawSyncModeRowMethod;
        private static MethodInfo _winDrawHotkeyRowMethod;
        private static MethodInfo _winCaptureKeyDownMethod;
        private static MethodInfo _winDrawPauseDialSectionMethod;
        private static MethodInfo _winDrawLanguageModeRowMethod;
        private static MethodInfo _winDrawTailGroupMethod;
        private static MethodInfo _winDrawAccessoryGroupMethod;
        private static MethodInfo _winDrawTitleScaleGroupMethod;
        private static MethodInfo _winDrawShadowedTitleMethod;
        private static MethodInfo _winDrawTabbedViewMethod;
        private static MethodInfo _winDrawStatusBarMethod;
        private static MethodInfo _winClosePanelMethod;

        private static FieldInfo _accRowIdField;
        private static FieldInfo _accRowEnabledField;
        private static FieldInfo _accRowRequireSlotField;

        internal static bool Initialize(Assembly asm, List<string> missing)
        {
            WindowType = SkinSyncBridge.RequireType("SkinSyncMod.SkinSyncWindow", missing);
            AccessoryRowType = SkinSyncBridge.RequireType("SkinSyncMod.SkinSyncWindow+AccessoryRow", missing);
            BlackWhiteSkinType = SkinSyncBridge.RequireType("SkinSyncMod.BlackWhiteSkin", missing);
            I18nType = SkinSyncBridge.RequireType("SkinSyncMod.SkinSyncI18n", missing);

            _bwSkinField = SkinSyncBridge.RequireField(BlackWhiteSkinType, "_skin", missing);
            _bwPushMethod = SkinSyncBridge.RequireMethod(BlackWhiteSkinType, "Push", Type.EmptyTypes, missing);
            _bwPopMethod = SkinSyncBridge.RequireMethod(BlackWhiteSkinType, "Pop", Type.EmptyTypes, missing);
            _bwDrawBorderMethod = SkinSyncBridge.RequireMethod(BlackWhiteSkinType, "DrawBorder", new[] { typeof(Rect), typeof(float) }, missing);
            _bwDrawHLineMethod = SkinSyncBridge.RequireMethod(BlackWhiteSkinType, "DrawHLine", new[] { typeof(Rect) }, missing);
            _bwDrawCloseXMethod = SkinSyncBridge.RequireMethod(BlackWhiteSkinType, "DrawCloseX", new[] { typeof(Rect), typeof(float) }, missing);

            _bwHeaderStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "HeaderStyle", missing);
            _bwSectionHeaderStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "SectionHeaderStyle", missing);
            _bwHeaderButtonStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "HeaderButtonStyle", missing);
            _bwTabStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "TabStyle", missing);
            _bwTabActiveStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "TabActiveStyle", missing);
            _bwButtonStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "ButtonStyle", missing);
            _bwControlBtnStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "ControlBtnStyle", missing);
            _bwControlBtnActiveStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "ControlBtnActiveStyle", missing);
            _bwCardStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "CardStyle", missing);
            _bwRowLabelStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "RowLabelStyle", missing);
            _bwSingleLineLabelStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "SingleLineLabelStyle", missing);
            _bwBodyTextStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "BodyTextStyle", missing);
            _bwMutedLabelStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "MutedLabelStyle", missing);
            _bwValueBoxStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "ValueBoxStyle", missing);
            _bwSliderTrackStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "SliderTrackStyle", missing);
            _bwSliderThumbStyleProp = SkinSyncBridge.RequireProp(BlackWhiteSkinType, "SliderThumbStyle", missing);

            _i18nTMethod = SkinSyncBridge.RequireMethod(I18nType, "T", new[] { typeof(string) }, missing);
            _i18nFMethod = SkinSyncBridge.RequireMethod(I18nType, "F", new[] { typeof(string), typeof(object[]) }, missing);
            _i18nLocalizeWearSlotMethod = SkinSyncBridge.RequireMethod(I18nType, "LocalizeWearSlot", new[] { typeof(string) }, missing);
            _i18nIsChineseMethod = SkinSyncBridge.RequireMethod(I18nType, "UseChinese", Type.EmptyTypes, missing);

            _winTabKeysField = SkinSyncBridge.RequireField(WindowType, "TabKeys", missing);
            _winGetCurrentSkinField = SkinSyncBridge.RequireField(WindowType, "_getCurrentSkin", missing);
            _winGetAccessoriesField = SkinSyncBridge.RequireField(WindowType, "_getAccessories", missing);
            _winTabField = SkinSyncBridge.RequireField(WindowType, "_tab", missing);
            _winSettingsScrollField = SkinSyncBridge.RequireField(WindowType, "_settingsScroll", missing);
            _winAccessoriesScrollField = SkinSyncBridge.RequireField(WindowType, "_accessoriesScroll", missing);
            _winCurrentExpandedField = SkinSyncBridge.RequireField(WindowType, "_currentExpanded", missing);
            _winDrawingEmbeddedField = SkinSyncBridge.RequireField(WindowType, "_drawingEmbedded", missing);
            _winMeasuredStandaloneWField = SkinSyncBridge.RequireField(WindowType, "_measuredStandaloneOuterW", missing);
            _winMeasuredEmbeddedWField = SkinSyncBridge.RequireField(WindowType, "_measuredEmbeddedOuterW", missing);
            _winLayoutGridWField = SkinSyncBridge.RequireField(WindowType, "_layoutGridWidth", missing);
            _winHasLayoutSnapshotField = SkinSyncBridge.RequireField(WindowType, "_hasLayoutSnapshot", missing);
            _winTailResetUntilField = SkinSyncBridge.RequireField(WindowType, "_tailResetConfirmUntil", missing);
            _winWinWField = SkinSyncBridge.RequireField(WindowType, "_winW", missing);
            _winWinHField = SkinSyncBridge.RequireField(WindowType, "_winH", missing);
            _winCapPanelField = SkinSyncBridge.RequireField(WindowType, "_capturingPanel", missing);
            _winCapNextField = SkinSyncBridge.RequireField(WindowType, "_capturingNext", missing);
            _winCapPrevField = SkinSyncBridge.RequireField(WindowType, "_capturingPrev", missing);
            _winCapRescanField = SkinSyncBridge.RequireField(WindowType, "_capturingRescan", missing);

            _winSnapshotLayoutMethod = SkinSyncBridge.RequireMethod(WindowType, "SnapshotLayoutState", new[] { typeof(bool) }, missing);
            _winClearTextFocusMethod = SkinSyncBridge.RequireMethod(WindowType, "ClearTextFocus", Type.EmptyTypes, missing);
            _winCalcButtonWidthMethod = SkinSyncBridge.RequireMethod(WindowType, "CalcButtonWidth",
                new[] { typeof(GUIStyle), typeof(string), typeof(float), typeof(float) }, missing);
            _winReserveVerticalCenterSlotMethod = SkinSyncBridge.RequireMethod(WindowType, "ReserveVerticalCenterSlot",
                new[] { typeof(float), typeof(float) }, missing);
            _winDrawSectionHeaderMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawSectionHeader",
                new[] { typeof(string), typeof(bool) }, missing);
            _winBeginSubBlockMethod = SkinSyncBridge.RequireMethod(WindowType, "BeginSubBlock", Type.EmptyTypes, missing);
            _winEndSubBlockMethod = SkinSyncBridge.RequireMethod(WindowType, "EndSubBlock", Type.EmptyTypes, missing);
            _winBeginVerticalScrollMethod = SkinSyncBridge.RequireMethod(WindowType, "BeginVerticalScroll", new[] { typeof(Vector2) }, missing);
            _winFlushPendingTailSaveMethod = SkinSyncBridge.RequireMethod(WindowType, "FlushPendingTailSave", Type.EmptyTypes, missing);
            _winCancelKeyCaptureMethod = SkinSyncBridge.RequireMethod(WindowType, "CancelKeyCapture", Type.EmptyTypes, missing);
            _winDrawSwitchMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawSwitch", new[] { typeof(string), typeof(bool) }, missing);
            _winDrawSyncModeRowMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawSyncModeRow", Type.EmptyTypes, missing);
            _winDrawHotkeyRowMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawHotkeyRow",
                new[] { typeof(string), typeof(ConfigEntry<KeyboardShortcut>), typeof(bool).MakeByRefType(), typeof(Action) }, missing);
            _winCaptureKeyDownMethod = SkinSyncBridge.RequireMethod(WindowType, "CaptureKeyDownIfNeeded", Type.EmptyTypes, missing);
            _winDrawPauseDialSectionMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawPauseDialSection", Type.EmptyTypes, missing);
            _winDrawLanguageModeRowMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawLanguageModeRow",
                new[] { typeof(string), typeof(ConfigEntry<string>) }, missing);
            _winDrawTailGroupMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawTailGroup", Type.EmptyTypes, missing);
            _winDrawAccessoryGroupMethod = AccessoryRowType != null
                ? SkinSyncBridge.RequireMethod(WindowType, "DrawAccessoryGroup", new[] { AccessoryRowType }, missing)
                : null;
            _winDrawTitleScaleGroupMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawTitleScaleGroup", new[] { typeof(float) }, missing);
            _winDrawShadowedTitleMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawShadowedTitle",
                new[] { typeof(Rect), typeof(string), typeof(GUIStyle) }, missing);
            _winDrawTabbedViewMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawTabbedView", Type.EmptyTypes, missing);
            _winDrawStatusBarMethod = SkinSyncBridge.RequireMethod(WindowType, "DrawStatusBar", Type.EmptyTypes, missing);
            _winClosePanelMethod = SkinSyncBridge.RequireMethod(WindowType, "ClosePanel", Type.EmptyTypes, missing);

            _accRowIdField = SkinSyncBridge.RequireField(AccessoryRowType, "Id", missing);
            _accRowEnabledField = SkinSyncBridge.RequireField(AccessoryRowType, "Enabled", missing);
            _accRowRequireSlotField = SkinSyncBridge.RequireField(AccessoryRowType, "RequireSlot", missing);

            return missing.Count == 0;
        }

        // ---- BlackWhiteSkin 封装 ----

        internal static GUISkin RawSkin => _bwSkinField?.GetValue(null) as GUISkin;
        internal static void PushSkin() => _bwPushMethod?.Invoke(null, null);
        internal static void PopSkin() => _bwPopMethod?.Invoke(null, null);
        internal static void DrawBorder(Rect rect, float thickness) => _bwDrawBorderMethod?.Invoke(null, new object[] { rect, thickness });
        internal static void DrawHLine(Rect rect) => _bwDrawHLineMethod?.Invoke(null, new object[] { rect });
        internal static void DrawCloseX(Rect rect, float thickness) => _bwDrawCloseXMethod?.Invoke(null, new object[] { rect, thickness });

        internal static GUIStyle HeaderStyle => ReadStyle(_bwHeaderStyleProp);
        internal static GUIStyle SectionHeaderStyle => ReadStyle(_bwSectionHeaderStyleProp);
        internal static GUIStyle HeaderButtonStyle => ReadStyle(_bwHeaderButtonStyleProp);
        internal static GUIStyle TabStyle => ReadStyle(_bwTabStyleProp);
        internal static GUIStyle TabActiveStyle => ReadStyle(_bwTabActiveStyleProp);
        internal static GUIStyle ButtonStyle => ReadStyle(_bwButtonStyleProp);
        internal static GUIStyle ControlBtnStyle => ReadStyle(_bwControlBtnStyleProp);
        internal static GUIStyle ControlBtnActiveStyle => ReadStyle(_bwControlBtnActiveStyleProp);
        internal static GUIStyle CardStyle => ReadStyle(_bwCardStyleProp);
        internal static GUIStyle RowLabelStyle => ReadStyle(_bwRowLabelStyleProp);
        internal static GUIStyle SingleLineLabelStyle => ReadStyle(_bwSingleLineLabelStyleProp);
        internal static GUIStyle BodyTextStyle => ReadStyle(_bwBodyTextStyleProp);
        internal static GUIStyle MutedLabelStyle => ReadStyle(_bwMutedLabelStyleProp);
        internal static GUIStyle ValueBoxStyle => ReadStyle(_bwValueBoxStyleProp);
        internal static GUIStyle SliderTrackStyle => ReadStyle(_bwSliderTrackStyleProp);
        internal static GUIStyle SliderThumbStyle => ReadStyle(_bwSliderThumbStyleProp);

        private static GUIStyle ReadStyle(PropertyInfo prop)
            => prop?.GetValue(null, null) as GUIStyle ?? GUIStyle.none;

        // ---- SkinSyncI18n 封装 ----

        internal static string CoreT(string key)
            => _i18nTMethod?.Invoke(null, new object[] { key }) as string ?? key;

        internal static string CoreF(string key, params object[] args)
            => _i18nFMethod?.Invoke(null, new object[] { key, args }) as string ?? key;

        internal static string LocalizeWearSlot(string slot)
            => _i18nLocalizeWearSlotMethod?.Invoke(null, new object[] { slot }) as string ?? (slot ?? "");

        internal static bool IsChineseLanguage()
        {
            if (_i18nIsChineseMethod == null) return false;
            try { return _i18nIsChineseMethod.Invoke(null, null) is bool b && b; }
            catch { return false; }
        }

        // ---- SkinSyncWindow 字段与方法封装 ----

        internal static string[] TabKeys => _winTabKeysField?.GetValue(null) as string[] ?? Array.Empty<string>();

        internal static string GetCurrentSkin(object win)
        {
            if (win == null || _winGetCurrentSkinField == null) return "";
            return (_winGetCurrentSkinField.GetValue(win) as Func<string>)?.Invoke() ?? "";
        }

        internal static List<AccessoryRowView> GetAccessoryRows(object win)
        {
            var result = new List<AccessoryRowView>();
            if (win == null || _winGetAccessoriesField == null) return result;
            var del = _winGetAccessoriesField.GetValue(win) as Delegate;
            var enumerable = del?.DynamicInvoke() as IEnumerable;
            if (enumerable == null) return result;

            foreach (object item in enumerable)
            {
                if (item == null) continue;
                result.Add(new AccessoryRowView
                {
                    RawBox = item,
                    Id = _accRowIdField?.GetValue(item) as string ?? "",
                    Enabled = _accRowEnabledField?.GetValue(item) is bool en && en,
                    RequireSlot = _accRowRequireSlotField?.GetValue(item) as string,
                });
            }
            return result;
        }

        internal static int GetTab(object win) => win != null && _winTabField?.GetValue(win) is int t ? t : 0;
        internal static void SetTab(object win, int tab) { if (win != null) _winTabField?.SetValue(win, tab); }

        internal static Vector2 GetSettingsScroll(object win) => win != null && _winSettingsScrollField?.GetValue(win) is Vector2 v ? v : Vector2.zero;
        internal static void SetSettingsScroll(object win, Vector2 v) { if (win != null) _winSettingsScrollField?.SetValue(win, v); }

        internal static Vector2 GetAccessoriesScroll(object win) => win != null && _winAccessoriesScrollField?.GetValue(win) is Vector2 v ? v : Vector2.zero;
        internal static void SetAccessoriesScroll(object win, Vector2 v) { if (win != null) _winAccessoriesScrollField?.SetValue(win, v); }

        internal static Dictionary<string, bool> GetCurrentExpanded(object win)
            => win != null ? _winCurrentExpandedField?.GetValue(win) as Dictionary<string, bool> : null;

        internal static bool GetDrawingEmbedded(object win) => win != null && _winDrawingEmbeddedField?.GetValue(win) is bool b && b;
        internal static void SetDrawingEmbedded(object win, bool v) { if (win != null) _winDrawingEmbeddedField?.SetValue(win, v); }

        internal static float GetMeasuredStandaloneW(object win) => win != null && _winMeasuredStandaloneWField?.GetValue(win) is float f ? f : 0f;
        internal static void SetMeasuredStandaloneW(object win, float v) { if (win != null) _winMeasuredStandaloneWField?.SetValue(win, v); }

        internal static float GetMeasuredEmbeddedW(object win) => win != null && _winMeasuredEmbeddedWField?.GetValue(win) is float f ? f : 0f;
        internal static void SetMeasuredEmbeddedW(object win, float v) { if (win != null) _winMeasuredEmbeddedWField?.SetValue(win, v); }

        internal static float GetLayoutGridWidth(object win) => win != null && _winLayoutGridWField?.GetValue(win) is float f ? f : 734f;
        internal static void SetLayoutGridWidth(object win, float v) { if (win != null) _winLayoutGridWField?.SetValue(win, v); }

        internal static void SetHasLayoutSnapshot(object win, bool v) { if (win != null) _winHasLayoutSnapshotField?.SetValue(win, v); }
        internal static void SetTailResetConfirmUntil(object win, float v) { if (win != null) _winTailResetUntilField?.SetValue(win, v); }

        internal static float GetWinW(object win) => win != null && _winWinWField?.GetValue(win) is float f ? f : 1440f;
        internal static float GetWinH(object win) => win != null && _winWinHField?.GetValue(win) is float f ? f : 900f;

        internal static float GetScrollContentWidth(object win)
            => Mathf.Max(260f, GetLayoutGridWidth(win) - 8f);

        /// <summary>调用 SkinSyncWindow IMGUI 反射方法，并在遇到 ExitGUIException 时剥离 TargetInvocationException 原样重抛。</summary>
        internal static object InvokeUnwrapGui(MethodInfo method, object target, params object[] args)
        {
            if (method == null) return null;
            try
            {
                return method.Invoke(target, args);
            }
            catch (TargetInvocationException tie)
            {
                Exception inner = tie.InnerException;
                while (inner is TargetInvocationException nested && nested.InnerException != null)
                {
                    inner = nested.InnerException;
                }
                if (inner is ExitGUIException)
                {
                    ExceptionDispatchInfo.Capture(inner).Throw();
                }
                throw;
            }
        }

        internal static void SnapshotLayoutState(object win, bool embedded)
            => InvokeUnwrapGui(_winSnapshotLayoutMethod, win, embedded);

        internal static void ClearTextFocus()
            => InvokeUnwrapGui(_winClearTextFocusMethod, null);

        internal static float CalcButtonWidth(GUIStyle style, string text, float minWidth, float extraPad = 16f)
            => InvokeUnwrapGui(_winCalcButtonWidthMethod, null, style, text, minWidth, extraPad) is float f ? f : minWidth;

        internal static Rect ReserveVerticalCenterSlot(float width, float height)
            => InvokeUnwrapGui(_winReserveVerticalCenterSlotMethod, null, width, height) is Rect r ? r : new Rect(0, 0, width, height);

        internal static void DrawSectionHeader(string title, bool first = false)
            => InvokeUnwrapGui(_winDrawSectionHeaderMethod, null, title, first);

        internal static void BeginSubBlock() => InvokeUnwrapGui(_winBeginSubBlockMethod, null);
        internal static void EndSubBlock() => InvokeUnwrapGui(_winEndSubBlockMethod, null);

        internal static Vector2 BeginVerticalScroll(Vector2 scroll)
            => InvokeUnwrapGui(_winBeginVerticalScrollMethod, null, scroll) is Vector2 v ? v : scroll;

        internal static void FlushPendingTailSave(object win) => InvokeUnwrapGui(_winFlushPendingTailSaveMethod, win);
        internal static void CancelKeyCapture(object win) => InvokeUnwrapGui(_winCancelKeyCaptureMethod, win);

        internal static bool DrawSwitch(string label, bool value)
            => InvokeUnwrapGui(_winDrawSwitchMethod, null, label, value) is bool b ? b : value;

        internal static void DrawSyncModeRow(object win) => InvokeUnwrapGui(_winDrawSyncModeRowMethod, win);

        internal static void DrawHotkeyRow(object win, string label, ConfigEntry<KeyboardShortcut> entry, int whichSlot)
        {
            if (win == null || _winDrawHotkeyRowMethod == null || entry == null) return;
            FieldInfo activeField = whichSlot == 0 ? _winCapPanelField
                : (whichSlot == 1 ? _winCapNextField : (whichSlot == 2 ? _winCapPrevField : _winCapRescanField));
            bool capturing = activeField?.GetValue(win) is bool b && b;
            Action onStart = () =>
            {
                if (whichSlot != 0) _winCapPanelField?.SetValue(win, false);
                if (whichSlot != 1) _winCapNextField?.SetValue(win, false);
                if (whichSlot != 2) _winCapPrevField?.SetValue(win, false);
                if (whichSlot != 3) _winCapRescanField?.SetValue(win, false);
            };
            var args = new object[] { label, entry, capturing, onStart };
            try
            {
                InvokeUnwrapGui(_winDrawHotkeyRowMethod, win, args);
            }
            finally
            {
                if (args[2] is bool updated) activeField?.SetValue(win, updated);
            }
        }

        internal static void CaptureKeyDownIfNeeded(object win) => InvokeUnwrapGui(_winCaptureKeyDownMethod, win);
        internal static void DrawPauseDialSection(object win) => InvokeUnwrapGui(_winDrawPauseDialSectionMethod, win);
        internal static void DrawLanguageModeRow(string label, ConfigEntry<string> entry)
            => InvokeUnwrapGui(_winDrawLanguageModeRowMethod, null, label, entry);

        internal static void DrawTailGroup(object win) => InvokeUnwrapGui(_winDrawTailGroupMethod, win);
        internal static void DrawAccessoryGroup(object win, object boxedRow)
            => InvokeUnwrapGui(_winDrawAccessoryGroupMethod, win, boxedRow);

        internal static float DrawTitleScaleGroup(object win, float rightLimitX)
            => InvokeUnwrapGui(_winDrawTitleScaleGroupMethod, win, rightLimitX) is float f ? f : rightLimitX;

        internal static void DrawShadowedTitle(Rect rect, string text, GUIStyle style)
            => InvokeUnwrapGui(_winDrawShadowedTitleMethod, null, rect, text, style);

        internal static void DrawTabbedView(object win) => InvokeUnwrapGui(_winDrawTabbedViewMethod, win);
        internal static void DrawStatusBar(object win) => InvokeUnwrapGui(_winDrawStatusBarMethod, win);
        internal static void ClosePanel(object win) => InvokeUnwrapGui(_winClosePanelMethod, win);
    }
}
