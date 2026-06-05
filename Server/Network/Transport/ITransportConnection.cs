namespace Server.Network.Transport
{
    /// <summary>
    /// 客户端类型枚举：PC 桌面端、Micro 微端、H5 网页端、Mobile 移动端
    /// </summary>
    public enum ClientType
    {
        PC = 0,
        Micro = 1,
        H5 = 2,
        Mobile = 3
    }

    /// <summary>
    /// 传输连接抽象接口，所有 WebSocket 连接需实现此接口
    /// </summary>
    public interface ITransportConnection
    {
        /// <summary>连接唯一标识</summary>
        string ConnectionId { get; }

        /// <summary>客户端类型</summary>
        ClientType ClientType { get; }

        /// <summary>远端地址</summary>
        string RemoteAddress { get; }

        /// <summary>是否仍处于连接状态</summary>
        bool IsConnected { get; }

        /// <summary>最后一次活动时间</summary>
        DateTime LastActivity { get; set; }

        /// <summary>发送二进制数据</summary>
        void Send(byte[] data);

        /// <summary>发送文本消息（JSON）</summary>
        void SendText(string json);

        /// <summary>断开连接</summary>
        void Disconnect(string reason);

        /// <summary>收到二进制数据时触发</summary>
        event Action<byte[]>? OnBinaryReceived;

        /// <summary>收到文本消息时触发</summary>
        event Action<string>? OnTextReceived;

        /// <summary>连接断开时触发，参数为断开原因</summary>
        event Action<string>? OnDisconnected;
    }
}
