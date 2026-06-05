using Server.Data.Behavior;
using Server.Scripting;

namespace Server.Envir
{
    /// <summary>
    /// 热重载服务 — 使用 FileSystemWatcher 监听 Lua 脚本和怪物行为 JSON 变更，
    /// 自动重新加载对应文件，无需重启服务器。
    /// </summary>
    public static class HotReloadService
    {
        private static FileSystemWatcher? _behaviorWatcher;
        private static FileSystemWatcher? _scriptWatcher;
        private static bool _started;
        private static readonly object _lock = new();

        // 去重节流：防止同一文件短时间内被多次触发
        private static readonly Dictionary<string, DateTime> _recentEvents = new(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(500);

        /// <summary>
        /// 启动文件监听。
        /// </summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;

            var behaviorDir = Path.GetFullPath("./datas/monsters/behaviors");
            var scriptsDir = Path.GetFullPath("./datas/scripts");

            StartWatcher(ref _behaviorWatcher, behaviorDir, "*.json", OnBehaviorChanged, "怪物行为");
            StartWatcher(ref _scriptWatcher, scriptsDir, "*.lua", OnScriptChanged, "Lua脚本");

            LogService.Log("[热重载] 服务已启动");
        }

        /// <summary>
        /// 停止文件监听。
        /// </summary>
        public static void Stop()
        {
            _behaviorWatcher?.Dispose();
            _behaviorWatcher = null;
            _scriptWatcher?.Dispose();
            _scriptWatcher = null;
            _started = false;
            LogService.Log("[热重载] 服务已停止");
        }

        private static void StartWatcher(ref FileSystemWatcher? watcher, string directory, string filter, FileSystemEventHandler handler, string label)
        {
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                LogService.Log($"[热重载] 目录已创建: {directory}");
            }

            watcher = new FileSystemWatcher(directory, filter)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime,
                EnableRaisingEvents = true,
            };

            watcher.Changed += handler;
            watcher.Created += handler;

            // 防抖动：短时间内同一文件只处理一次
            watcher.Changed += (s, e) => Debounce(e.FullPath, () => handler(s, e));
            watcher.Created += (s, e) => Debounce(e.FullPath, () => handler(s, e));

            LogService.Log($"[热重载] 监听 {label}: {directory}");
        }

        private static void Debounce(string path, Action action)
        {
            lock (_lock)
            {
                if (_recentEvents.TryGetValue(path, out var lastTime) &&
                    (DateTime.UtcNow - lastTime) < _debounceInterval)
                    return;

                _recentEvents[path] = DateTime.UtcNow;
            }

            action();
        }

        private static void OnBehaviorChanged(object sender, FileSystemEventArgs e)
        {
            // 短暂延迟确保文件写入完成
            Thread.Sleep(200);
            BehaviorLoader.LoadFile(e.FullPath);
        }

        private static void OnScriptChanged(object sender, FileSystemEventArgs e)
        {
            Thread.Sleep(200);
            LuaNPCEngine.ReloadScript(e.FullPath);
        }
    }
}
