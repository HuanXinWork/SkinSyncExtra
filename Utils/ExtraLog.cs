using BepInEx.Logging;

namespace SkinSyncExtra
{
    /// <summary>集中封装 SkinSyncExtra 的 BepInEx 日志输出，避免静态工具类直接依赖插件实例。</summary>
    internal static class ExtraLog
    {
        private static ManualLogSource _logger;

        internal static void Init(ManualLogSource logger)
        {
            _logger = logger;
        }

        internal static void Debug(string msg)
        {
#if DEBUG
            _logger?.LogInfo("[Debug] " + msg);
#endif
        }

        internal static void Info(string msg)
        {
            _logger?.LogInfo(msg);
        }

        internal static void Warning(string msg)
        {
            _logger?.LogWarning(msg);
        }

        internal static void Error(string msg)
        {
            _logger?.LogError(msg);
        }
    }
}
