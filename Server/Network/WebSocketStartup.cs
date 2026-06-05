using System.Collections.Concurrent;
using System.Net.WebSockets;
using Server.Envir;
using Server.Network.Transport;

namespace Server.Network
{
    /// <summary>
    /// WebSocket 服务器启动配置
    /// 使用 ASP.NET Core Kestrel 在独立端口启动 WebSocket 服务
    /// </summary>
    public static class WebSocketStartup
    {
        private static WebApplication? _app;
        private static Task? _runTask;

        /// <summary>
        /// 启动 WebSocket 服务器
        /// </summary>
        public static void Start()
        {
            if (!Config.EnableWebSocket)
            {
                LogService.Log("WebSocket 服务器在配置中已禁用。");
                return;
            }

            try
            {
                var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                {
                    ContentRootPath = AppContext.BaseDirectory,
                    WebRootPath = null // WebSocket 服务器无需静态文件
                });

                // 配置 Kestrel 在指定端口监听
                builder.WebHost.ConfigureKestrel(options =>
                {
                    options.ListenAnyIP(Config.WebSocketPort);
                });

                // 最小化服务注册
                builder.Services.AddCors(options =>
                {
                    options.AddPolicy("AllowAll", policy =>
                    {
                        policy.AllowAnyOrigin()
                              .AllowAnyMethod()
                              .AllowAnyHeader();
                    });
                });

                _app = builder.Build();

                // 配置中间件
                _app.UseCors("AllowAll");

                // 启用 WebSocket 中间件
                _app.UseWebSockets(new WebSocketOptions
                {
                    KeepAliveInterval = TimeSpan.FromSeconds(30)
                });

                // 映射 WebSocket 端点
                MapWebSocketEndpoint(_app);

                // 健康检查端点
                _app.MapGet("/health", () => Results.Ok(new
                {
                    status = "websocket_healthy",
                    port = Config.WebSocketPort,
                    connections = TransportManager.TotalCount,
                    pc = TransportManager.PCCount,
                    micro = TransportManager.MicroCount,
                    h5 = TransportManager.H5Count,
                    mobile = TransportManager.MobileCount
                }));

                // 在后台运行
                _runTask = Task.Run(async () =>
                {
                    try
                    {
                        LogService.Log($"WebSocket 服务器正在端口 {Config.WebSocketPort} 上启动...");
                        await _app.RunAsync();
                    }
                    catch (Exception ex)
                    {
                        LogService.Log($"WebSocket 服务器错误: {ex.Message}");
                    }
                });

                LogService.Log($"WebSocket 服务器已启动在 http://0.0.0.0:{Config.WebSocketPort}");
            }
            catch (Exception ex)
            {
                LogService.Log($"WebSocket 服务器启动失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 停止 WebSocket 服务器
        /// </summary>
        public static async Task StopAsync()
        {
            // 断开所有 WebSocket 连接
            TransportManager.DisconnectAll("服务器关闭");

            if (_app != null)
            {
                await _app.StopAsync();
                _app = null;
                LogService.Log("WebSocket 服务器已停止。");
            }
        }

        /// <summary>
        /// 映射 WebSocket 端点
        /// </summary>
        private static void MapWebSocketEndpoint(WebApplication app)
        {
            app.Map("/ws", async (HttpContext context) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsync("仅支持 WebSocket 连接");
                    return;
                }

                // 从查询参数解析客户端类型
                // URL 格式: ws://host:port/ws?type=micro|h5|mobile
                ClientType clientType = ParseClientType(context.Request.Query["type"].FirstOrDefault());

                string remoteAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                string connectionId = Guid.NewGuid().ToString("N");

                WebSocket webSocket;
                try
                {
                    webSocket = await context.WebSockets.AcceptWebSocketAsync();
                }
                catch (Exception ex)
                {
                    LogService.Log($"WebSocket 握手失败 [{remoteAddress}]: {ex.Message}");
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return;
                }

                // 创建传输连接并注册
                var transportConn = new WebSocketTransportConnection(
                    webSocket, connectionId, clientType, remoteAddress);

                // 注册断开事件：自动从管理器注销
                transportConn.OnDisconnected += reason =>
                {
                    TransportManager.Unregister(connectionId);
                };

                if (!TransportManager.Register(transportConn))
                {
                    transportConn.Disconnect("连接注册失败");
                    return;
                }

                LogService.Log($"[WebSocket] 新连接: {clientType} [{connectionId[..8]}...] 来自 {remoteAddress}");

                // 启动接收循环
                transportConn.StartReceiveLoop();

                // 等待连接断开（此方法将保持挂起直到 WebSocket 关闭）
                try
                {
                    // 等待接收任务完成（连接断开时自然结束）
                    await Task.Delay(Timeout.Infinite, CancellationToken.None);
                }
                catch (OperationCanceledException)
                {
                    // 正常关闭
                }
            });
        }

        /// <summary>
        /// 解析查询参数中的客户端类型
        /// </summary>
        private static ClientType ParseClientType(string? typeParam)
        {
            return typeParam?.ToLowerInvariant() switch
            {
                "micro" => ClientType.Micro,
                "h5" => ClientType.H5,
                "mobile" => ClientType.Mobile,
                _ => ClientType.PC // 默认 PC 端
            };
        }
    }
}
