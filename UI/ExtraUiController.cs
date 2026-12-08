using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>绑定到每个 SkinSyncWindow 实例的扩展 UI 状态控制器，统一管理医疗调色盘、配件搜索、立绘摘要与台词编辑器状态。</summary>
    internal sealed partial class ExtraUiController
    {
        internal const float EmbeddedDefaultOuterW = 760f;
        internal const float ScrollbarReserveW = 26f;
        internal const float ScrollContentRightPad = 8f;
        internal const float ButtonHeight = 44f;
        internal const float ControlHeight = 40f;
        internal const float RowGap = 6f;

        private static readonly ConditionalWeakTable<object, ExtraUiController> _byWindow
            = new ConditionalWeakTable<object, ExtraUiController>();
        private static readonly List<WeakReference<ExtraUiController>> _allControllers
            = new List<WeakReference<ExtraUiController>>();

        private readonly object _window;

        internal int LastEmbeddedDrawFrame = -10;
        internal bool OpenedInEmbeddedHost;
        internal float MeasuredEmbeddedOuterH;

        private ExtraUiController(object window)
        {
            _window = window;
        }

        internal static ExtraUiController ForWindow(object window)
        {
            if (window == null) return null;
            if (_byWindow.TryGetValue(window, out var existing)) return existing;

            var created = new ExtraUiController(window);
            _byWindow.Add(window, created);
            _allControllers.Add(new WeakReference<ExtraUiController>(created));
            return created;
        }

        internal static bool TryCloseAnyOpenPalette()
        {
            bool closedAny = false;
            for (int i = _allControllers.Count - 1; i >= 0; i--)
            {
                if (!_allControllers[i].TryGetTarget(out var ctrl))
                {
                    _allControllers.RemoveAt(i);
                    continue;
                }
                if (ctrl.IsWoundPaletteOpen)
                {
                    ctrl.CloseWoundPalette();
                    closedAny = true;
                }
            }
            return closedAny;
        }

        /// <summary>在 Plugin.Update 主动巡检内嵌态（CuSaveManager）打开的调色盘，切走页签或关窗超 5 帧即自动收起，防残留吞 ESC。</summary>
        internal static void TickStaleEmbeddedPalettes()
        {
            int frame = Time.frameCount;
            for (int i = _allControllers.Count - 1; i >= 0; i--)
            {
                if (!_allControllers[i].TryGetTarget(out var ctrl))
                {
                    _allControllers.RemoveAt(i);
                    continue;
                }
                if (ctrl.IsWoundPaletteOpen && ctrl.OpenedInEmbeddedHost && frame - ctrl.LastEmbeddedDrawFrame > 5)
                {
                    ctrl.CloseWoundPalette();
                }
            }
        }

        internal static void DisposeAll()
        {
            for (int i = _allControllers.Count - 1; i >= 0; i--)
            {
                if (_allControllers[i].TryGetTarget(out var ctrl))
                {
                    ctrl.Dispose();
                }
            }
            _allControllers.Clear();
        }

        private float GetScrollContentWidth() => SkinSyncUiBridge.GetScrollContentWidth(_window);
        private string GetCurrentSkin() => SkinSyncUiBridge.GetCurrentSkin(_window);
        private Dictionary<string, bool> GetCurrentExpanded() => SkinSyncUiBridge.GetCurrentExpanded(_window);
        private bool IsDrawingEmbedded => SkinSyncUiBridge.GetDrawingEmbedded(_window);
        private void SetHasLayoutSnapshot(bool v) => SkinSyncUiBridge.SetHasLayoutSnapshot(_window, v);
        private void SetTab(int tab) => SkinSyncUiBridge.SetTab(_window, tab);
    }
}
