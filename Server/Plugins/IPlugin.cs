namespace Server.Plugins
{
    /// <summary>
    /// 插件接口 — 所有插件 DLL 必须实现此接口以被 PluginLoader 自动发现。
    /// </summary>
    public interface IPlugin
    {
        /// <summary>插件名称</summary>
        string Name { get; }

        /// <summary>插件版本</summary>
        string Version { get; }

        /// <summary>插件描述</summary>
        string Description { get; }

        /// <summary>
        /// 插件初始化。在服务器启动时调用。
        /// </summary>
        void Initialize();

        /// <summary>
        /// 插件关闭。在服务器停止时调用。
        /// </summary>
        void Shutdown();
    }
}
