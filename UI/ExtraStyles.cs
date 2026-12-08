using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>补充 SkinSync v1.2.10 BlackWhiteSkin 中缺失的 MutedWrapStyle 与 TextAreaStyle，复用核心皮肤字体与黑白配色。</summary>
    internal static class ExtraStyles
    {
        private static GUISkin _sourceSkin;
        private static GUIStyle _mutedWrapStyle;
        private static GUIStyle _textAreaStyle;

        internal static GUIStyle MutedWrapStyle
        {
            get
            {
                EnsureBuilt();
                return _mutedWrapStyle ?? SkinSyncUiBridge.MutedLabelStyle;
            }
        }

        internal static GUIStyle TextAreaStyle
        {
            get
            {
                EnsureBuilt();
                return _textAreaStyle ?? GUI.skin.textArea;
            }
        }

        private static void EnsureBuilt()
        {
            GUISkin coreSkin = SkinSyncUiBridge.RawSkin;
            if (coreSkin == null) return;
            if (ReferenceEquals(coreSkin, _sourceSkin) && _mutedWrapStyle != null && _textAreaStyle != null) return;

            _sourceSkin = coreSkin;
            GUIStyle mutedBase = SkinSyncUiBridge.MutedLabelStyle;
            if (mutedBase != null && mutedBase != GUIStyle.none)
            {
                _mutedWrapStyle = new GUIStyle(mutedBase)
                {
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(2, 2, 3, 3),
                };
            }

            // 从 BlackWhiteSkin.textField 克隆多行编辑框样式，保留暗底/白框/字体并开启换行与左上对齐
            GUIStyle tfBase = coreSkin.textField ?? GUI.skin.textField;
            if (tfBase != null)
            {
                _textAreaStyle = new GUIStyle(tfBase)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 18,
                    fontStyle = FontStyle.Normal,
                    border = new RectOffset(1, 1, 1, 1),
                    padding = new RectOffset(10, 10, 6, 6),
                    margin = new RectOffset(0, 0, 0, 0),
                    wordWrap = true,
                    clipping = TextClipping.Clip,
                };
            }
        }
    }
}
