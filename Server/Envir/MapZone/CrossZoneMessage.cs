using System.Drawing;
using Zircon.Server.Models;

namespace Server.Envir.MapZone
{
    /// <summary>
    /// 跨区消息类型
    /// </summary>
    public enum CrossZoneMessageType
    {
        /// <summary>玩家到达目标 Zone</summary>
        PlayerArriving,
        /// <summary>玩家离开当前 Zone</summary>
        PlayerDeparting,
        /// <summary>全服喊话</summary>
        GlobalShout,
        /// <summary>行会聊天</summary>
        GuildChat,
        /// <summary>私聊</summary>
        Whisper,
        /// <summary>服务器公告</summary>
        ServerAnnouncement,
        /// <summary>服务器关闭</summary>
        Shutdown,
    }

    /// <summary>
    /// 跨区消息 — 用于 Zone 之间以及主线程与 Zone 之间的通信
    /// </summary>
    public sealed class CrossZoneMessage
    {
        /// <summary>消息类型</summary>
        public CrossZoneMessageType Type;

        /// <summary>关联的玩家对象（跨区传送时使用）</summary>
        public PlayerObject? Player;

        /// <summary>文本内容（聊天/公告）</summary>
        public string? Text;

        /// <summary>目标地图索引</summary>
        public int TargetMapIndex;

        /// <summary>目标坐标</summary>
        public Point TargetLocation;

        /// <summary>附加数据</summary>
        public object? Data;
    }
}
