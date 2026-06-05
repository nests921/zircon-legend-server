using System.Collections.Concurrent;
using Server.Network.Transport;

namespace Server.Network.Mobile
{
    /// <summary>
    /// 移动端会话信息
    /// </summary>
    public class MobileSessionInfo
    {
        /// <summary>重连令牌</summary>
        public string Token { get; init; } = string.Empty;

        /// <summary>用户标识（账号 ID）</summary>
        public string UserId { get; init; } = string.Empty;

        /// <summary>原始连接 ID</summary>
        public string OriginalConnectionId { get; init; } = string.Empty;

        /// <summary>客户端类型</summary>
        public ClientType ClientType { get; init; }

        /// <summary>初次连接时间</summary>
        public DateTime ConnectedAt { get; init; } = DateTime.UtcNow;

        /// <summary>断开时间（断线时设置）</summary>
        public DateTime? DisconnectedAt { get; set; }

        /// <summary>连接的弱引用，避免阻止 GC 回收已断开的连接对象</summary>
        public WeakReference<ITransportConnection>? ConnectionRef { get; set; }

        /// <summary>是否在重连窗口内（断线后 3 分钟内可重连）</summary>
        public bool IsWithinReconnectWindow =>
            DisconnectedAt.HasValue &&
            (DateTime.UtcNow - DisconnectedAt.Value).TotalMinutes < 3;
    }

    /// <summary>
    /// 移动端会话管理器 — Token 机制重连
    /// 断线 3 分钟内可通过 Token 恢复会话
    /// 使用 WeakReference 避免内存泄漏
    /// </summary>
    public static class MobileSessionManager
    {
        /// <summary>Token → 会话信息映射</summary>
        private static readonly ConcurrentDictionary<string, MobileSessionInfo> Sessions = new();

        /// <summary>用户 ID → Token 映射（快速查找）</summary>
        private static readonly ConcurrentDictionary<string, string> UserTokenMap = new();

        /// <summary>重连窗口（分钟）</summary>
        public const int ReconnectWindowMinutes = 3;

        /// <summary>
        /// 创建新会话并生成 Token
        /// </summary>
        public static MobileSessionInfo CreateSession(ITransportConnection connection, string userId)
        {
            string token = GenerateToken();

            var session = new MobileSessionInfo
            {
                Token = token,
                UserId = userId,
                OriginalConnectionId = connection.ConnectionId,
                ClientType = connection.ClientType,
                ConnectionRef = new WeakReference<ITransportConnection>(connection)
            };

            Sessions[token] = session;
            UserTokenMap[userId] = token;

            return session;
        }

        /// <summary>
        /// 尝试通过 Token 恢复会话
        /// </summary>
        /// <param name="token">重连令牌</param>
        /// <param name="newConnection">新的连接对象</param>
        /// <returns>恢复成功返回 true</returns>
        public static bool TryReconnect(string token, ITransportConnection newConnection)
        {
            if (!Sessions.TryGetValue(token, out var session))
            {
                return false;
            }

            // 检查重连窗口
            if (!session.IsWithinReconnectWindow)
            {
                // 超出窗口，清理旧会话
                RemoveSession(token);
                return false;
            }

            // 更新旧连接引用为新连接
            session.ConnectionRef = new WeakReference<ITransportConnection>(newConnection);
            session.OriginalConnectionId = newConnection.ConnectionId;
            session.DisconnectedAt = null; // 重置断开时间

            return true;
        }

        /// <summary>
        /// 标记会话已断开（设置断开时间，允许重连）
        /// </summary>
        public static void MarkDisconnected(string connectionId)
        {
            foreach (var kvp in Sessions)
            {
                if (kvp.Value.OriginalConnectionId == connectionId)
                {
                    kvp.Value.DisconnectedAt = DateTime.UtcNow;
                    return;
                }
            }
        }

        /// <summary>
        /// 获取会话信息
        /// </summary>
        public static MobileSessionInfo? GetSession(string token)
        {
            Sessions.TryGetValue(token, out var session);
            return session;
        }

        /// <summary>
        /// 通过用户 ID 获取会话
        /// </summary>
        public static MobileSessionInfo? GetSessionByUserId(string userId)
        {
            if (UserTokenMap.TryGetValue(userId, out var token))
            {
                return GetSession(token);
            }
            return null;
        }

        /// <summary>
        /// 获取连接的活跃状态
        /// </summary>
        public static bool IsConnectionAlive(string token)
        {
            if (!Sessions.TryGetValue(token, out var session)) return false;
            if (session.ConnectionRef == null) return false;

            if (session.ConnectionRef.TryGetTarget(out var conn))
            {
                return conn.IsConnected;
            }

            // 连接已被 GC 回收
            return false;
        }

        /// <summary>
        /// 移除会话
        /// </summary>
        public static void RemoveSession(string token)
        {
            if (Sessions.TryRemove(token, out var session))
            {
                UserTokenMap.TryRemove(session.UserId, out _);
            }
        }

        /// <summary>
        /// 清理过期会话（超出重连窗口的已断开会话）
        /// </summary>
        public static void CleanupExpiredSessions()
        {
            var expiredTokens = Sessions
                .Where(kvp =>
                {
                    var s = kvp.Value;
                    // 连接已断开且超出重连窗口
                    if (s.DisconnectedAt.HasValue &&
                        (DateTime.UtcNow - s.DisconnectedAt.Value).TotalMinutes >= ReconnectWindowMinutes)
                        return true;

                    // 弱引用目标已回收（连接对象已被 GC）
                    if (s.ConnectionRef != null && !s.ConnectionRef.TryGetTarget(out _))
                        return true;

                    return false;
                })
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var token in expiredTokens)
            {
                RemoveSession(token);
            }
        }

        /// <summary>
        /// 生成唯一 Token
        /// </summary>
        private static string GenerateToken()
        {
            // 使用 GUID 和时间戳的组合生成唯一令牌
            string raw = $"{Guid.NewGuid():N}{DateTime.UtcNow.Ticks}";
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(raw);
            // 使用简单哈希缩短长度
            var hash = System.Security.Cryptography.SHA256.HashData(bytes);
            return Convert.ToHexString(hash)[..32].ToLowerInvariant();
        }
    }
}
