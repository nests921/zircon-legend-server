using System.Collections.Concurrent;
using Server.Envir;

namespace Server.Network.Transport
{
    /// <summary>
    /// 传输管理器 — 管理所有 WebSocket 传输连接的注册、注销和广播
    /// </summary>
    public static class TransportManager
    {
        /// <summary>所有活跃的传输连接</summary>
        public static readonly ConcurrentDictionary<string, ITransportConnection> Connections = new();

        /// <summary>PC 桌面端连接数</summary>
        public static int PCCount => CountByType(ClientType.PC);

        /// <summary>Micro 微端连接数</summary>
        public static int MicroCount => CountByType(ClientType.Micro);

        /// <summary>H5 网页端连接数</summary>
        public static int H5Count => CountByType(ClientType.H5);

        /// <summary>Mobile 移动端连接数</summary>
        public static int MobileCount => CountByType(ClientType.Mobile);

        /// <summary>总连接数</summary>
        public static int TotalCount => Connections.Count;

        /// <summary>
        /// 注册一个传输连接
        /// </summary>
        public static bool Register(ITransportConnection connection)
        {
            if (Connections.TryAdd(connection.ConnectionId, connection))
            {
                LogService.Log($"[传输管理器] 连接注册: {connection.ClientType} [{connection.ConnectionId[..8]}...] 来自 {connection.RemoteAddress}");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 注销一个传输连接
        /// </summary>
        public static bool Unregister(string connectionId)
        {
            if (Connections.TryRemove(connectionId, out var conn))
            {
                LogService.Log($"[传输管理器] 连接注销: {conn.ClientType} [{connectionId[..8]}...]");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 获取指定类型的连接数
        /// </summary>
        public static int CountByType(ClientType type)
        {
            int count = 0;
            foreach (var kvp in Connections)
            {
                if (kvp.Value.ClientType == type)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// 向所有非 PC 的 Web 端客户端广播数据
        /// </summary>
        public static void BroadcastToWebClients(byte[] data)
        {
            foreach (var kvp in Connections)
            {
                var conn = kvp.Value;
                if (conn.ClientType != ClientType.PC && conn.IsConnected)
                {
                    conn.Send(data);
                }
            }
        }

        /// <summary>
        /// 向所有指定类型的客户端广播数据
        /// </summary>
        public static void BroadcastToType(ClientType type, byte[] data)
        {
            foreach (var kvp in Connections)
            {
                var conn = kvp.Value;
                if (conn.ClientType == type && conn.IsConnected)
                {
                    conn.Send(data);
                }
            }
        }

        /// <summary>
        /// 向所有已连接客户端广播数据
        /// </summary>
        public static void BroadcastAll(byte[] data)
        {
            foreach (var kvp in Connections)
            {
                var conn = kvp.Value;
                if (conn.IsConnected)
                {
                    conn.Send(data);
                }
            }
        }

        /// <summary>
        /// 断开所有连接（通常在服务器关闭时调用）
        /// </summary>
        public static void DisconnectAll(string reason)
        {
            foreach (var kvp in Connections)
            {
                if (kvp.Value.IsConnected)
                {
                    kvp.Value.Disconnect(reason);
                }
            }
            Connections.Clear();
        }

        /// <summary>
        /// 清理已断开的连接
        /// </summary>
        public static void CleanupDisconnected()
        {
            var deadIds = Connections
                .Where(kvp => !kvp.Value.IsConnected)
                .Select(kvp => kvp.Key)
                .ToList();

            foreach (var id in deadIds)
            {
                Unregister(id);
            }
        }
    }
}
