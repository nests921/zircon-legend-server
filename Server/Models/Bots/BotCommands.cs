using Library;
using Library.Network;
using Library.SystemModels;
using Server.Envir;
using System.Linq;

namespace Zircon.Server.Models.Bots
{
    /// <summary>
    /// 假人 GM 命令 — 通过 @BOT / @BOT_COUNT / @BOT_AUTO / @BOT_CLEAR 控制假人系统
    /// 使用方法见 PlayerChat.cs 中 Chat() 方法内的 @ 命令路由
    /// </summary>
    public static class BotCommands
    {
        /// <summary>
        /// @BOT — 查看假人系统状态
        /// </summary>
        public static void Status(PlayerObject sender)
        {
            sender.Connection.ReceiveChat("====== 假人系统状态 ======", MessageType.System);
            sender.Connection.ReceiveChat(BotManager.GetStatus(), MessageType.System);
            sender.Connection.ReceiveChat($"已加载档案: {string.Join(", ", BotManager.GetProfiles().Select(p => p.Name))}", MessageType.System);
            sender.Connection.ReceiveChat("==========================", MessageType.System);
        }

        /// <summary>
        /// @BOT_COUNT <数量> — 设置假人数量并关闭自动调节
        /// </summary>
        public static void SetCount(PlayerObject sender, string[] parts)
        {
            if (parts.Length < 2 || !int.TryParse(parts[1], out int count) || count < 0)
            {
                sender.Connection.ReceiveChat("用法: @BOT_COUNT <数量> (0-500)", MessageType.System);
                return;
            }

            BotManager.SetTargetCount(count);
            sender.Connection.ReceiveChat($"假人数量已设置为: {count}, 自动调节已关闭", MessageType.System);
            sender.Connection.ReceiveChat(BotManager.GetStatus(), MessageType.System);
        }

        /// <summary>
        /// @BOT_AUTO <on/off> — 开启或关闭自动调节
        /// </summary>
        public static void SetAuto(PlayerObject sender, string[] parts)
        {
            if (parts.Length < 2)
            {
                bool current = BotManager.AutoScale;
                sender.Connection.ReceiveChat($"自动调节当前状态: {(current ? "开启" : "关闭")}", MessageType.System);
                sender.Connection.ReceiveChat("用法: @BOT_AUTO on 或 @BOT_AUTO off", MessageType.System);
                return;
            }

            bool enable = parts[1].ToLower() is "on" or "1" or "true" or "开启";
            BotManager.SetAutoScale(enable);
            sender.Connection.ReceiveChat($"假人自动调节已{(enable ? "开启" : "关闭")}", MessageType.System);
            sender.Connection.ReceiveChat(BotManager.GetStatus(), MessageType.System);
        }

        /// <summary>
        /// @BOT_CLEAR — 清除所有假人
        /// </summary>
        public static void Clear(PlayerObject sender)
        {
            int count = BotManager.ActiveBots.Count;
            BotManager.ClearAllBots();
            sender.Connection.ReceiveChat($"已清除 {count} 个假人", MessageType.System);
        }

        /// <summary>
        /// @BOT_SPAWN <数量> — 手动生成指定数量的假人（不改变自动调节模式）
        /// </summary>
        public static void Spawn(PlayerObject sender, string[] parts)
        {
            if (parts.Length < 2 || !int.TryParse(parts[1], out int count) || count <= 0)
            {
                sender.Connection.ReceiveChat("用法: @BOT_SPAWN <数量>", MessageType.System);
                return;
            }

            BotManager.SpawnBots(count);
            sender.Connection.ReceiveChat($"已生成 {count} 个假人, 当前总数: {BotManager.ActiveBots.Count}", MessageType.System);
        }

        /// <summary>
        /// @BOT_RELOAD — 重载配置档案和聊天模板
        /// </summary>
        public static void Reload(PlayerObject sender)
        {
            Zircon.Server.Models.Bots.Chat.ChatService.Reload();
            sender.Connection.ReceiveChat("聊天模板已重载", MessageType.System);
            sender.Connection.ReceiveChat("配置档案已重载", MessageType.System);
        }
    }
}
