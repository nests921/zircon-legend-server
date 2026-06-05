using System.Reflection;
using Server.Commands;
using Server.Envir;

namespace Server.Plugins
{
    /// <summary>
    /// 插件加载器 — 扫描 ./plugins/*.dll，自动发现 IPlugin 实现并初始化，
    /// 同时扫描插件程序集中的 [Command] GM 命令。
    /// </summary>
    public static class PluginLoader
    {
        private static readonly List<IPlugin> _plugins = new();
        private static readonly string _pluginsDir = "./plugins";

        /// <summary>
        /// 加载所有插件并初始化。
        /// </summary>
        public static void LoadAll()
        {
            if (!Directory.Exists(_pluginsDir))
            {
                Directory.CreateDirectory(_pluginsDir);
                LogService.Log($"[插件系统] 目录已创建: {_pluginsDir}");
                return;
            }

            int pluginCount = 0;
            foreach (var dllPath in Directory.GetFiles(_pluginsDir, "*.dll"))
            {
                try
                {
                    var assembly = Assembly.LoadFrom(dllPath);

                    // 扫描插件中的 [Command] 命令
                    CommandRegistry.ScanAssembly(assembly);

                    // 查找 IPlugin 实现
                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.IsAbstract || type.IsInterface) continue;
                        if (!typeof(IPlugin).IsAssignableFrom(type)) continue;

                        if (Activator.CreateInstance(type) is IPlugin plugin)
                        {
                            plugin.Initialize();
                            _plugins.Add(plugin);
                            pluginCount++;
                            LogService.Log($"[插件系统] 已加载: {plugin.Name} v{plugin.Version}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"[插件系统] 加载失败 [{dllPath}]: {ex.Message}");
                }
            }

            LogService.Log($"[插件系统] 共加载 {pluginCount} 个插件");
        }

        /// <summary>
        /// 关闭所有插件。
        /// </summary>
        public static void ShutdownAll()
        {
            foreach (var plugin in _plugins)
            {
                try
                {
                    plugin.Shutdown();
                    LogService.Log($"[插件系统] 已关闭: {plugin.Name}");
                }
                catch (Exception ex)
                {
                    LogService.Log($"[插件系统] 关闭插件失败 [{plugin.Name}]: {ex.Message}");
                }
            }
            _plugins.Clear();
        }

        /// <summary>
        /// 获取所有已加载的插件。
        /// </summary>
        public static IReadOnlyList<IPlugin> GetPlugins() => _plugins.AsReadOnly();
    }
}
