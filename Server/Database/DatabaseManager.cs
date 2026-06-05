using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Server.Database.Providers;
using Server.Envir;

namespace Server.Database
{
    /// <summary>
    /// 数据库管理器 — 管理所有数据库提供者和路由策略
    /// </summary>
    public static class DatabaseManager
    {
        /// <summary>当前使用的数据库提供者</summary>
        public static IDatabaseProvider? Current { get; private set; }

        /// <summary>双写路由器（启用双库时不为 null）</summary>
        public static DualWriteRouter? Router { get; private set; }

        /// <summary>所有可用数据库提供者列表</summary>
        public static List<IDatabaseProvider> AvailableProviders { get; } = new();

        /// <summary>是否已初始化</summary>
        public static bool Initialized { get; private set; }

        /// <summary>
        /// 初始化数据库管理器
        /// 必须在 DatabaseService.Load() 之后调用
        /// </summary>
        public static async Task InitializeAsync()
        {
            if (Initialized) return;

            AvailableProviders.Clear();

            // 创建主库提供者（包装现有的 MirDB Session）
            var session = DatabaseService.CurrentSession;
            if (session == null)
            {
                LogService.Log("[数据库管理器] 错误: MirDB Session 尚未初始化，请确保在 DatabaseService.Load() 之后调用");
                return;
            }

            var primary = new MirDBProvider(session, "MirDB-Primary");
            await primary.ConnectAsync();
            AvailableProviders.Add(primary);

            // 如果配置了双数据库
            if (Config.EnableDualDatabase)
            {
                IDatabaseProvider? secondary = null;

                // 根据配置创建备库提供者
                switch (Config.SecondaryDatabaseType?.ToLowerInvariant())
                {
                    case "mysql":
                    case "mariadb":
                        if (!string.IsNullOrEmpty(Config.SecondaryDatabaseConnectionString))
                        {
                            secondary = new MySQLProvider(
                                Config.SecondaryDatabaseConnectionString,
                                "MySQL-Secondary");
                        }
                        break;

                    case "mirdb":
                        // 备库可以是另一个 MirDB 实例
                        // 此处简化处理，使用内存提供者
                        secondary = new InMemoryProvider("MirDB-Secondary");
                        break;

                    default:
                        LogService.Log($"[数据库管理器] 不支持的备库类型: {Config.SecondaryDatabaseType}，使用内存提供者");
                        secondary = new InMemoryProvider("Fallback-InMemory");
                        break;
                }

                if (secondary != null)
                {
                    await secondary.ConnectAsync();
                    AvailableProviders.Add(secondary);

                    // 创建双写路由器
                    Router = new DualWriteRouter(primary, secondary);
                    await Router.ConnectAsync();
                    Current = Router;

                    LogService.Log($"[数据库管理器] 双数据库模式已启用: 主={primary.Name}, 备={secondary.Name}");
                }
                else
                {
                    Current = primary;
                    LogService.Log("[数据库管理器] 双数据库配置不完整，使用单库模式");
                }
            }
            else
            {
                Current = primary;
                LogService.Log("[数据库管理器] 单数据库模式 (主库: MirDB)");
            }

            Initialized = true;
        }

        /// <summary>
        /// 切换数据库提供者（GM 命令使用）
        /// </summary>
        public static async Task<bool> SwitchProvider(int index)
        {
            if (index < 0 || index >= AvailableProviders.Count)
                return false;

            var provider = AvailableProviders[index];
            if (!provider.IsConnected)
            {
                bool ok = await provider.ConnectAsync();
                if (!ok) return false;
            }

            // 如果是路由器，则切换路由器
            if (Current is DualWriteRouter router && provider != router.Primary && provider != router.Secondary)
            {
                // 替换路由器中的某个提供者
                // 简化处理：直接切换 Current
            }

            Current = provider;
            LogService.Log($"[数据库管理器] 切换到数据库: {provider.Name}");
            return true;
        }

        /// <summary>
        /// 设置写入模式
        /// </summary>
        public static void SetWriteMode(WriteMode mode)
        {
            if (Router != null)
            {
                Router.CurrentWriteMode = mode;
                LogService.Log($"[数据库管理器] 写入模式已切换为: {mode}");
            }
        }

        /// <summary>
        /// 设置读取模式
        /// </summary>
        public static void SetReadMode(ReadMode mode)
        {
            if (Router != null)
            {
                Router.CurrentReadMode = mode;
                LogService.Log($"[数据库管理器] 读取模式已切换为: {mode}");
            }
        }

        /// <summary>
        /// 重置故障转移状态
        /// </summary>
        public static void ResetFailover()
        {
            if (Router != null)
            {
                // 重新检测主库
                var task = Router.PingAsync();
                task.Wait(5000);
                LogService.Log($"[数据库管理器] 故障转移状态已重置");
            }
        }

        /// <summary>
        /// 获取所有提供者的状态摘要
        /// </summary>
        public static string GetStatusSummary()
        {
            var lines = new List<string>();
            lines.Add($"====== 数据库状态 ======");
            lines.Add($"当前提供者: {Current?.Name ?? "(null)"}");
            lines.Add($"路由器: {(Router != null ? "启用" : "未启用")}");
            lines.Add($"模式: {(Router != null ? $"写入={Router.CurrentWriteMode}, 读取={Router.CurrentReadMode}" : "单库")}");
            lines.Add($"故障转移: {(Router?.IsFailedOver == true ? "已切换" : "正常")}");
            lines.Add("");

            for (int i = 0; i < AvailableProviders.Count; i++)
            {
                var p = AvailableProviders[i];
                var stats = p.GetStats();
                lines.Add($"  [{i}] {stats.Name} | 类型: {stats.Type} | 状态: {stats.Status} | " +
                          $"大小: {FormatSize(stats.SizeBytes)} | 账号: {stats.TotalAccounts} | 角色: {stats.TotalCharacters}");
            }

            lines.Add($"========================");
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// 格式化文件大小
        /// </summary>
        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}
