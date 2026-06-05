namespace Zircon.Server.Models
{
    /// <summary>
    /// 聊天处理 — Chat / ObserverChat / 敏感词过滤
    /// </summary>
    public sealed partial class PlayerObject
    {
        // 此文件为 PlayerObject 拆分占位
        // 实际方法从 PlayerObject.cs 迁移至此（partial class）
        //
        // 迁移的方法:
        // - Chat(string text) — 核心聊天处理 (行 ~1261)
        // - ObserverChat(SConnection con, string text) — 观察者聊天 (行 ~3447)
        // - 聊天相关的私有辅助方法
    }
}
