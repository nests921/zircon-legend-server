using System;
using System.Threading.Tasks;
using Library;
using Library.Network;
using Server.Database;
using Server.Envir;
using Zircon.Server.Models;

namespace Server.Commands
{
    /// <summary>
    /// 数据库管理 GM 命令
    /// </summary>
    public static class DatabaseCommands
    {
        /// <summary>
        /// @DB — 查看数据库状态概要
        /// </summary>
        [Command("DB", Description = "查看数据库状态（类型/大小/账号数/写入模式/可用列表）")]
        public static void DbStatus(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            string summary = DatabaseManager.GetStatusSummary();
            foreach (string line in summary.Split(Environment.NewLine))
            {
                player.Connection.ReceiveChat(line, MessageType.System);
            }
        }

        /// <summary>
        /// @DB_SWITCH — 切换数据库提供者
        /// </summary>
        [Command("DB_SWITCH", Description = "切换数据库 @DB_SWITCH <编号>")]
        public static async void DbSwitch(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            if (args.Length < 1)
            {
                player.Connection.ReceiveChat("用法: @DB_SWITCH <提供者编号>", MessageType.System);
                player.Connection.ReceiveChat("可用提供者:", MessageType.System);
                for (int i = 0; i < DatabaseManager.AvailableProviders.Count; i++)
                {
                    var p = DatabaseManager.AvailableProviders[i];
                    var stats = p.GetStats();
                    player.Connection.ReceiveChat($"  [{i}] {stats.Name} ({stats.Type}) — 状态: {stats.Status}", MessageType.System);
                }
                return;
            }

            if (!int.TryParse(args[0], out int index))
            {
                player.Connection.ReceiveChat("编号必须是数字！", MessageType.System);
                return;
            }

            bool success = await DatabaseManager.SwitchProvider(index);
            if (success)
            {
                var current = DatabaseManager.Current;
                player.Connection.ReceiveChat($"已切换到数据库: {current?.Name}", MessageType.System);
            }
            else
            {
                player.Connection.ReceiveChat($"切换失败（编号 {index} 无效或数据库无法连接）", MessageType.System);
            }
        }

        /// <summary>
        /// @DB_BACKUP — 手动备份当前数据库
        /// </summary>
        [Command("DB_BACKUP", Description = "手动备份数据库")]
        public static async void DbBackup(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            player.Connection.ReceiveChat("开始备份数据库...", MessageType.System);

            try
            {
                var current = DatabaseManager.Current;
                if (current == null)
                {
                    player.Connection.ReceiveChat("当前没有活动的数据库提供者。", MessageType.System);
                    return;
                }

                string backupPath = await current.BackupAsync();
                player.Connection.ReceiveChat($"数据库备份完成: {backupPath}", MessageType.System);
            }
            catch (Exception ex)
            {
                player.Connection.ReceiveChat($"备份失败: {ex.Message}", MessageType.System);
                LogService.Log(ex);
            }
        }

        /// <summary>
        /// @DB_MODE — 设置写入模式
        /// </summary>
        [Command("DB_MODE", Description = "设置数据库写入模式 @DB_MODE dual|primary|secondary")]
        public static void DbMode(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            if (DatabaseManager.Router == null)
            {
                player.Connection.ReceiveChat("当前未启用双数据库模式，无需设置写入模式。", MessageType.System);
                return;
            }

            if (args.Length < 1)
            {
                player.Connection.ReceiveChat($"当前写入模式: {DatabaseManager.Router.CurrentWriteMode}", MessageType.System);
                player.Connection.ReceiveChat("用法: @DB_MODE dual|primary|secondary", MessageType.System);
                return;
            }

            WriteMode mode = args[0].ToLowerInvariant() switch
            {
                "dual" or "双写" => WriteMode.DualWrite,
                "primary" or "主库" => WriteMode.PrimaryOnly,
                "secondary" or "备库" => WriteMode.SecondaryOnly,
                _ => WriteMode.DualWrite
            };

            DatabaseManager.SetWriteMode(mode);
            player.Connection.ReceiveChat($"写入模式已设置为: {mode}", MessageType.System);
        }

        /// <summary>
        /// @DB_SYNC — 从主库同步数据到备库
        /// </summary>
        [Command("DB_SYNC", Description = "从主库同步数据到备库 @DB_SYNC")]
        public static async void DbSync(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            if (DatabaseManager.Router == null)
            {
                player.Connection.ReceiveChat("当前未启用双数据库模式，无需同步。", MessageType.System);
                return;
            }

            player.Connection.ReceiveChat("开始同步主库到备库...", MessageType.System);
            bool success = await DatabaseManager.Router.SyncToSecondaryAsync();
            player.Connection.ReceiveChat(success ? "数据同步完成！" : "数据同步失败！", MessageType.System);
        }

        /// <summary>
        /// @DB_FAILOVER — 查看或重置故障转移状态
        /// </summary>
        [Command("DB_FAILOVER", Description = "查看/重置故障转移状态 @DB_FAILOVER [reset]")]
        public static void DbFailover(PlayerObject player, string[] args)
        {
            if (!DatabaseManager.Initialized)
            {
                player.Connection.ReceiveChat("数据库管理器尚未初始化。", MessageType.System);
                return;
            }

            if (DatabaseManager.Router == null)
            {
                player.Connection.ReceiveChat("当前未启用双数据库模式。", MessageType.System);
                return;
            }

            if (args.Length > 0 && args[0].ToLowerInvariant() == "reset")
            {
                DatabaseManager.ResetFailover();
                player.Connection.ReceiveChat("故障转移状态已重置。", MessageType.System);
                return;
            }

            player.Connection.ReceiveChat($"故障转移状态: {(DatabaseManager.Router.IsFailedOver ? "已切换到备库" : "正常（主库运行中）")}", MessageType.System);
            player.Connection.ReceiveChat($"主库连接: {DatabaseManager.Router.Primary.IsConnected}", MessageType.System);
            player.Connection.ReceiveChat($"备库连接: {DatabaseManager.Router.Secondary.IsConnected}", MessageType.System);
        }
    }
}
