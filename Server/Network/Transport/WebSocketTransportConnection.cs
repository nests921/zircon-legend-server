using System.Net.WebSockets;
using System.Text;

namespace Server.Network.Transport
{
    /// <summary>
    /// 基于 System.Net.WebSockets 的 WebSocket 连接封装
    /// 支持 Binary 和 Text 消息类型，自动启动接收循环
    /// </summary>
    public class WebSocketTransportConnection : ITransportConnection, IDisposable
    {
        private readonly WebSocket _webSocket;
        private readonly CancellationTokenSource _cts = new();
        private Task? _receiveTask;
        private volatile bool _disposed;

        /// <summary>连接唯一标识（GUID）</summary>
        public string ConnectionId { get; }

        /// <summary>客户端类型</summary>
        public ClientType ClientType { get; }

        /// <summary>远程地址</summary>
        public string RemoteAddress { get; }

        /// <summary>是否仍处于连接状态</summary>
        public bool IsConnected => !_disposed && _webSocket.State == WebSocketState.Open;

        /// <summary>最后一次活动时间</summary>
        public DateTime LastActivity { get; set; } = DateTime.UtcNow;

        /// <summary>收到二进制数据时触发</summary>
        public event Action<byte[]>? OnBinaryReceived;

        /// <summary>收到文本消息时触发</summary>
        public event Action<string>? OnTextReceived;

        /// <summary>连接断开时触发</summary>
        public event Action<string>? OnDisconnected;

        /// <summary>
        /// 构造 WebSocket 传输连接
        /// </summary>
        public WebSocketTransportConnection(WebSocket webSocket, string connectionId, ClientType clientType, string remoteAddress)
        {
            _webSocket = webSocket;
            ConnectionId = connectionId;
            ClientType = clientType;
            RemoteAddress = remoteAddress;
        }

        /// <summary>
        /// 启动接收循环（应在构造后立即调用）
        /// </summary>
        public void StartReceiveLoop()
        {
            _receiveTask = ReceiveLoopAsync();
        }

        /// <summary>
        /// 发送二进制数据（异步非阻塞）
        /// </summary>
        public void Send(byte[] data)
        {
            if (!IsConnected) return;

            try
            {
                // 使用 Task.Run 避免阻塞调用线程
                Task.Run(async () =>
                {
                    try
                    {
                        await _webSocket.SendAsync(
                            new ArraySegment<byte>(data),
                            WebSocketMessageType.Binary,
                            true,
                            _cts.Token);
                        LastActivity = DateTime.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        HandleDisconnect($"发送失败: {ex.Message}");
                    }
                });
            }
            catch
            {
                // 队列失败忽略
            }
        }

        /// <summary>
        /// 发送文本消息（JSON）
        /// </summary>
        public void SendText(string json)
        {
            if (!IsConnected) return;

            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                Task.Run(async () =>
                {
                    try
                    {
                        await _webSocket.SendAsync(
                            new ArraySegment<byte>(bytes),
                            WebSocketMessageType.Text,
                            true,
                            _cts.Token);
                        LastActivity = DateTime.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        HandleDisconnect($"发送文本失败: {ex.Message}");
                    }
                });
            }
            catch
            {
                // 队列失败忽略
            }
        }

        /// <summary>
        /// 断开连接
        /// </summary>
        public void Disconnect(string reason)
        {
            HandleDisconnect(reason);
        }

        /// <summary>
        /// 后台接收循环，持续读取 WebSocket 消息并派发事件
        /// </summary>
        private async Task ReceiveLoopAsync()
        {
            byte[] buffer = new byte[1024 * 64]; // 64KB 接收缓冲区

            try
            {
                while (!_cts.IsCancellationRequested && _webSocket.State == WebSocketState.Open)
                {
                    var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                    LastActivity = DateTime.UtcNow;

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await SendCloseAsync(WebSocketCloseStatus.NormalClosure, "客户端主动关闭");
                        HandleDisconnect("客户端主动关闭");
                        return;
                    }

                    // 读取完整消息（处理分片）
                    byte[] messageData = await ReadCompleteMessage(result, buffer);

                    if (result.MessageType == WebSocketMessageType.Binary)
                    {
                        OnBinaryReceived?.Invoke(messageData);
                    }
                    else if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string text = Encoding.UTF8.GetString(messageData);
                        OnTextReceived?.Invoke(text);
                    }
                }
            }
            catch (WebSocketException ex)
            {
                if (!_cts.IsCancellationRequested)
                    HandleDisconnect($"WebSocket异常: {ex.Message}");
            }
            catch (OperationCanceledException)
            {
                // 主动取消，不触发断开事件
            }
            catch (Exception ex)
            {
                if (!_cts.IsCancellationRequested)
                    HandleDisconnect($"接收循环异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 从 WebSocket 读取完整消息，自动合并分片帧
        /// </summary>
        private async Task<byte[]> ReadCompleteMessage(WebSocketReceiveResult firstResult, byte[] buffer)
        {
            if (firstResult.EndOfMessage)
            {
                // 单帧消息，直接拷贝返回
                byte[] data = new byte[firstResult.Count];
                Buffer.BlockCopy(buffer, 0, data, 0, firstResult.Count);
                return data;
            }

            // 多帧分片消息：先写入第一帧，再循环读取后续帧
            using var ms = new MemoryStream(firstResult.Count + 1024);
            ms.Write(buffer, 0, firstResult.Count);

            WebSocketReceiveResult result = firstResult;
            while (!result.EndOfMessage)
            {
                result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                ms.Write(buffer, 0, result.Count);
            }

            return ms.ToArray();
        }

        /// <summary>
        /// 发送关闭帧
        /// </summary>
        private async Task SendCloseAsync(WebSocketCloseStatus status, string reason)
        {
            try
            {
                if (_webSocket.State == WebSocketState.Open || _webSocket.State == WebSocketState.CloseReceived)
                {
                    await _webSocket.CloseAsync(status, reason, CancellationToken.None);
                }
            }
            catch
            {
                // 关闭阶段异常忽略
            }
        }

        /// <summary>
        /// 处理断开连接逻辑
        /// </summary>
        private void HandleDisconnect(string reason)
        {
            if (_disposed) return;
            _disposed = true;

            // 异步发送关闭帧
            Task.Run(async () =>
            {
                try
                {
                    await SendCloseAsync(WebSocketCloseStatus.NormalClosure, reason);
                }
                catch
                {
                    // 忽略
                }
            });

            OnDisconnected?.Invoke(reason);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cts.Cancel();
            _cts.Dispose();
            _webSocket.Dispose();
        }
    }
}
