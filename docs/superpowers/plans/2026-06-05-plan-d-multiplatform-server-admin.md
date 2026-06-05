# Plan D: 多端 + 多服 + Web管理 + 双数据库（阶段 9-10, 14-15）

> **对于 agentic workers:** 使用 superpowers:subagent-driven-development 或 superpowers:executing-plans 按任务逐步实施。

**目标:** WebSocket 多端支持（微端/H5/移动端）、Login Server + Redis 多服集群、Web 管理面板、MirDB+MySQL 双数据库冗余

**架构:** 四个子系统可部分并行。阶段 9 和 14 依赖阶段 4（MapZone），阶段 10 依赖阶段 7（可扩展性），阶段 15 依赖阶段 1（DatabaseService）。

**技术栈:** ASP.NET Core WebSocket / gRPC / StackExchange.Redis / Vue 3 / MySqlConnector / System.Threading.Channels

**前置:** Plan B（阶段4 MapZone）、Plan C（阶段7 可扩展性）

---

## 子计划 D1：多端支持（阶段 9）

### 任务 9.1：传输抽象层

**文件:**
- Create: `Server/Network/Transport/ITransportConnection.cs`
- Create: `Server/Network/Transport/TcpTransportConnection.cs`
- Create: `Server/Network/Transport/WebSocketTransportConnection.cs`
- Create: `Server/Network/Transport/TransportManager.cs`

- [ ] **Step 1: 创建 ITransportConnection 接口**

```csharp
// Server/Network/Transport/ITransportConnection.cs
namespace Server.Network.Transport
{
    public enum ClientType { PC = 0, Micro = 1, H5 = 2, Mobile = 3 }

    public interface ITransportConnection
    {
        string ConnectionId { get; }
        ClientType ClientType { get; }
        string RemoteAddress { get; }
        bool IsConnected { get; }
        DateTime LastActivity { get; set; }
        void Send(byte[] data);
        void SendText(string json);
        void Disconnect(string reason);
        event Action<byte[]>? OnBinaryReceived;
        event Action<string>? OnTextReceived;
        event Action<string>? OnDisconnected;
    }
}
```

- [ ] **Step 2: 创建 WebSocketTransportConnection**

```csharp
// Server/Network/Transport/WebSocketTransportConnection.cs
using System.Net.WebSockets;
using System.Collections.Concurrent;

namespace Server.Network.Transport
{
    public sealed class WebSocketTransportConnection : ITransportConnection
    {
        private static int _idCounter;
        private readonly WebSocket _socket;
        private readonly ClientType _clientType;
        private readonly byte[] _receiveBuffer = new byte[8192];

        public string ConnectionId { get; }
        public ClientType ClientType => _clientType;
        public string RemoteAddress { get; }
        public bool IsConnected => _socket.State == WebSocketState.Open;
        public DateTime LastActivity { get; set; } = DateTime.UtcNow;

        public event Action<byte[]>? OnBinaryReceived;
        public event Action<string>? OnTextReceived;
        public event Action<string>? OnDisconnected;

        public WebSocketTransportConnection(WebSocket socket, ClientType clientType, string remoteAddress)
        {
            ConnectionId = $"ws_{Interlocked.Increment(ref _idCounter)}";
            _socket = socket;
            _clientType = clientType;
            RemoteAddress = remoteAddress;
            _ = ReceiveLoop();
        }

        private async Task ReceiveLoop()
        {
            try
            {
                while (_socket.State == WebSocketState.Open)
                {
                    var result = await _socket.ReceiveAsync(
                        new ArraySegment<byte>(_receiveBuffer), CancellationToken.None);
                    LastActivity = DateTime.UtcNow;

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                        OnDisconnected?.Invoke("client_close");
                        return;
                    }

                    if (result.MessageType == WebSocketMessageType.Binary)
                    {
                        byte[] data = new byte[result.Count];
                        Buffer.BlockCopy(_receiveBuffer, 0, data, 0, result.Count);
                        OnBinaryReceived?.Invoke(data);
                    }
                    else if (result.MessageType == WebSocketMessageType.Text)
                    {
                        using var reader = new StreamReader(new MemoryStream(_receiveBuffer, 0, result.Count));
                        OnTextReceived?.Invoke(await reader.ReadToEndAsync());
                    }
                }
            }
            catch (WebSocketException ex) { OnDisconnected?.Invoke($"ws_error: {ex.Message}"); }
        }

        public void Send(byte[] data)
        {
            if (_socket.State != WebSocketState.Open) return;
            _socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Binary, true, CancellationToken.None);
        }

        public void SendText(string json)
        {
            if (_socket.State != WebSocketState.Open) return;
            byte[] data = Encoding.UTF8.GetBytes(json);
            _socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None);
        }

        public void Disconnect(string reason)
        {
            if (_socket.State == WebSocketState.Open)
                _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, reason, CancellationToken.None);
        }
    }
}
```

- [ ] **Step 3: 创建 TransportManager**

```csharp
// Server/Network/Transport/TransportManager.cs
namespace Server.Network.Transport
{
    public static class TransportManager
    {
        public static readonly ConcurrentDictionary<string, ITransportConnection> Connections = new();

        public static int PCCount => CountByType(ClientType.PC);
        public static int MicroCount => CountByType(ClientType.Micro);
        public static int H5Count => CountByType(ClientType.H5);
        public static int MobileCount => CountByType(ClientType.Mobile);

        private static int CountByType(ClientType type) =>
            Connections.Count(c => c.Value.ClientType == type);

        public static void BroadcastToWebClients(byte[] data)
        {
            foreach (var conn in Connections.Values)
            {
                if (!conn.IsConnected || conn.ClientType == ClientType.PC) continue;
                conn.Send(data);
            }
        }
    }
}
```

---

### 任务 9.2：WebSocket 服务器启动

**文件:**
- Create: `Server/Network/WebSocketStartup.cs`
- Modify: `Server/Program.cs`

```csharp
// Server/Network/WebSocketStartup.cs
namespace Server.Network
{
    public static class WebSocketStartup
    {
        private static WebApplication? _wsApp;

        public static void Start()
        {
            if (!Config.EnableWebSocket) return;

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.ConfigureKestrel(options =>
            {
                options.ListenAnyIP(Config.WebSocketPort);
            });

            _wsApp = builder.Build();
            _wsApp.UseWebSockets(new WebSocketOptions
            {
                KeepAliveInterval = TimeSpan.FromSeconds(30),
                ReceiveBufferSize = 8192
            });

            _wsApp.Map("/ws", async (HttpContext context) =>
            {
                if (!context.WebSockets.IsWebSocketRequest)
                {
                    context.Response.StatusCode = 400;
                    return;
                }

                string? typeStr = context.Request.Query["type"];
                ClientType clientType = typeStr switch
                {
                    "micro" => ClientType.Micro,
                    "h5" => ClientType.H5,
                    "mobile" => ClientType.Mobile,
                    _ => ClientType.H5
                };

                string remoteIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var ws = await context.WebSockets.AcceptWebSocketAsync();
                var conn = new WebSocketTransportConnection(ws, clientType, remoteIp);

                TransportManager.Connections[conn.ConnectionId] = conn;
                LogService.Log($"[WS] 连接: {conn.ConnectionId}, 类型={clientType}, IP={remoteIp}");

                var tcs = new TaskCompletionSource();
                conn.OnDisconnected += reason =>
                {
                    TransportManager.Connections.TryRemove(conn.ConnectionId, out _);
                    LogService.Log($"[WS] 断开: {conn.ConnectionId}, 原因={reason}");
                    tcs.TrySetResult();
                };

                await tcs.Task;
            });

            Task.Run(() => _wsApp!.RunAsync());
            LogService.Log($"WebSocket 服务器已启动: ws://0.0.0.0:{Config.WebSocketPort}");
        }
    }
}
```

- [ ] **Step: 在 Program.cs 中调用 WebSocketStartup.Start()**

---

### 任务 9.3：协议适配层

**文件:**
- Create: `Server/Network/Protocol/ProtocolAdapter.cs`
- Create: `Server/Network/Protocol/JsonProtocol.cs`

（代码内容参考设计文档阶段 9.3）

---

### 任务 9.4：微端资源服务

**文件:**
- Create: `Server/MicroClient/AssetServer.cs`
- Create: `Server/MicroClient/AssetEndpoints.cs`

```csharp
// Server/MicroClient/AssetServer.cs — 资源清单构建 + 预判推送
// Server/MicroClient/AssetEndpoints.cs — HTTP API:
//   GET /micro/manifest     — 资源清单
//   GET /micro/asset/{path} — 下载资源（支持 Range）
//   GET /micro/predict/{id} — 预判资源列表
```

---

### 任务 9.5：移动端重连 + 推送

**文件:**
- Create: `Server/Network/Mobile/MobileSessionManager.cs`
- Create: `Server/Network/Mobile/PushNotificationService.cs`

（代码内容参考设计文档阶段 9.6）

---

## 子计划 D2：多服架构（阶段 10）

### 任务 10.1：Login Server 项目

**文件:**
- Create: `LoginServer/LoginServer.csproj`
- Create: `LoginServer/Program.cs`
- Create: `LoginServer/Services/ServerRegistry.cs`
- Create: `LoginServer/Services/AccountService.cs`
- Create: `LoginServer/Protos/login.proto`

- [ ] **Step 1: 创建 LoginServer 项目**

```bash
cd "G:\传奇\传奇3\Server\zircon-legend-server-main"
dotnet new web -n LoginServer
cd LoginServer
dotnet add package Grpc.AspNetCore
dotnet add package StackExchange.Redis
```

- [ ] **Step 2: 定义 proto**

```protobuf
// LoginServer/Protos/login.proto
syntax = "proto3";
package zircon.login;

service LoginService {
    rpc Authenticate (LoginRequest) returns (LoginResponse);
    rpc GetServerList (ServerListRequest) returns (ServerListResponse);
}

service ServerRegistryService {
    rpc Register (RegisterRequest) returns (RegisterResponse);
    rpc Heartbeat (HeartbeatRequest) returns (HeartbeatResponse);
}

// 消息定义参考设计文档阶段 10.2...
```

- [ ] **Step 3: 实现 ServerRegistry**

```csharp
// LoginServer/Services/ServerRegistry.cs
public sealed class ServerRegistry
{
    private readonly ConcurrentDictionary<int, GameServerInstance> _servers = new();
    private static readonly TimeSpan HeartbeatTimeout = TimeSpan.FromSeconds(30);

    public List<ServerInfo> GetServerList()
    {
        var now = DateTime.UtcNow;
        foreach (var (id, instance) in _servers)
        {
            if (now - instance.LastHeartbeat > HeartbeatTimeout)
                instance.Status = ServerStatus.Offline;
        }

        return _servers.Values
            .Where(s => s.Status != ServerStatus.Offline)
            .OrderBy(s => s.LoadPercent)
            .Select(s => new ServerInfo { /* 映射 */ })
            .ToList();
    }

    public void Register(int serverId, RegisterRequest request) { /* ... */ }
    public void Heartbeat(int serverId, int onlinePlayers, int loadPercent) { /* ... */ }
}
```

---

### 任务 10.2：GameSvr → LoginSvr 客户端

**文件:**
- Create: `Server/MultiServer/GameServerInfo.cs`
- Create: `Server/MultiServer/LoginServerConnector.cs`

```csharp
// Server/MultiServer/LoginServerConnector.cs
using Grpc.Net.Client;

namespace Server.MultiServer
{
    public sealed class LoginServerConnector : IDisposable
    {
        private readonly GrpcChannel _channel;
        private readonly ServerRegistryService.ServerRegistryServiceClient _client;
        private readonly CancellationTokenSource _cts = new();

        public LoginServerConnector(string address)
        {
            _channel = GrpcChannel.ForAddress(address);
            _client = new ServerRegistryService.ServerRegistryServiceClient(_channel);
        }

        public async Task RegisterAsync()
        {
            await _client.RegisterAsync(new RegisterRequest
            {
                ServerId = Config.ServerId,
                Name = Config.ServerName,
                PublicIp = Config.PublicIPAddress,
                GamePort = Config.Port,
                WsPort = Config.WebSocketPort,
                MaxPlayers = Config.ConnectionLimit
            });
            StartHeartbeat();
        }

        private void StartHeartbeat()
        {
            Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    await _client.HeartbeatAsync(new HeartbeatRequest
                    {
                        ServerId = Config.ServerId,
                        OnlinePlayers = SEnvir.Players.Count,
                        LoadPercent = SEnvir.Players.Count * 100 / Math.Max(Config.ConnectionLimit, 1)
                    });
                    await Task.Delay(10000, _cts.Token);
                }
            });
        }

        public void Dispose() { _cts.Cancel(); _channel.Dispose(); }
    }
}
```

---

### 任务 10.3：Redis 跨服消息总线

**文件:**
- Create: `Server/MultiServer/CrossServer/CsMessageBus.cs`
- Create: `Server/MultiServer/CrossServer/CsChatService.cs`
- Create: `Server/MultiServer/CrossServer/CsArenaService.cs`
- Create: `Server/MultiServer/CrossServer/CsLeaderboard.cs`
- Create: `Server/MultiServer/CrossServer/CsAuctionHouse.cs`
- Create: `Server/MultiServer/CharacterMigration.cs`

- [ ] **Step 1: 安装 Redis NuGet**

```bash
cd Server
dotnet add package StackExchange.Redis
```

- [ ] **Step 2: 创建 CsMessageBus**

```csharp
// Server/MultiServer/CrossServer/CsMessageBus.cs
using StackExchange.Redis;

namespace Server.MultiServer.CrossServer
{
    public sealed class CrossServerMessageBus : IDisposable
    {
        private readonly ConnectionMultiplexer _redis;
        private readonly ISubscriber _subscriber;

        public ConnectionMultiplexer Redis => _redis;

        public CrossServerMessageBus(string connectionString)
        {
            _redis = ConnectionMultiplexer.Connect(connectionString);
            _subscriber = _redis.GetSubscriber();
        }

        public void Subscribe(string channel, Action<CsMessage> handler)
        {
            string fullChannel = $"zircon:cs:{channel}";
            _subscriber.Subscribe(fullChannel, (_, value) =>
            {
                try
                {
                    var msg = JsonSerializer.Deserialize<CsMessage>(value!);
                    if (msg != null) handler(msg);
                }
                catch (Exception ex) { LogService.Log($"跨服消息解析失败: {ex.Message}"); }
            });
        }

        public void Publish(string channel, CsMessage message)
        {
            message.FromServerId = Config.ServerId;
            message.Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _subscriber.Publish($"zircon:cs:{channel}", JsonSerializer.Serialize(message));
        }

        public void Dispose() => _redis.Dispose();
    }
}
```

类似地实现：`CsChatService`（订阅 chat 频道广播）、`CsArenaService`（Redis SortedSet 匹配）、`CsLeaderboard`（SortedSet 排行）、`CsAuctionHouse`（Hash 存储）、`CharacterMigration`（JSON 导入导出）。

---

## 子计划 D3：Web 管理面板（阶段 14）

### 任务 14.1：管理 API 端点

**文件:**
- Create: `Server/WebApi/Admin/AdminApiBase.cs`
- Create: `Server/WebApi/Admin/ScriptAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/ItemAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/MonsterAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/SkillAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/CommandAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/ConfigAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/DatabaseAdminEndpoints.cs`
- Create: `Server/WebApi/Admin/StreamEndpoints.cs`
- Create: `Server/WebApi/Admin/AuditLogService.cs`

所有端点在统一的 `WebApiStartup.MapEndpoints()` 中注册：

```csharp
var adminGroup = app.MapGroup("/api/admin")
    .RequireAuthorization(policy => policy.RequireRole("Admin", "SuperAdmin"));

ScriptAdminEndpoints.Map(adminGroup);
ItemAdminEndpoints.Map(adminGroup);
MonsterAdminEndpoints.Map(adminGroup);
SkillAdminEndpoints.Map(adminGroup);
CommandAdminEndpoints.Map(adminGroup);
ConfigAdminEndpoints.Map(adminGroup);
DatabaseAdminEndpoints.Map(adminGroup);
StreamEndpoints.Map(app); // SSE 不需要 group 前缀
```

（各端点代码参考设计文档阶段 14.3-14.9）

---

### 任务 14.2：前端 SPA

**文件:**
- Create: `Server/wwwroot/admin/index.html`
- Create: `Server/wwwroot/admin/js/app.js`
- Create: `Server/wwwroot/admin/js/pages/dashboard.js`
- Create: `Server/wwwroot/admin/js/pages/scripts.js`
- Create: `Server/wwwroot/admin/js/pages/items.js`
- Create: `Server/wwwroot/admin/js/pages/monsters.js`
- Create: `Server/wwwroot/admin/js/pages/skills.js`
- Create: `Server/wwwroot/admin/js/pages/commands.js`
- Create: `Server/wwwroot/admin/js/pages/config.js`
- Create: `Server/wwwroot/admin/css/style.css`

```javascript
// wwwroot/admin/js/app.js — SPA 路由 + SSE 实时数据
const API_BASE = '/api/admin';
let authToken = localStorage.getItem('admin_token');

const routes = {
    dashboard: DashboardPage,
    scripts: ScriptsPage,
    items: ItemsPage,
    monsters: MonstersPage,
    skills: SkillsPage,
    commands: CommandsPage,
    config: ConfigPage
};

function navigate(hash) {
    const route = hash.replace('#', '') || 'dashboard';
    const page = routes[route];
    if (page) page.render(document.getElementById('page-content'), { apiGet, apiPost });
}

// SSE 实时仪表盘
function connectSSE() {
    const es = new EventSource(`${API_BASE}/stream/dashboard`);
    es.onmessage = (e) => {
        const data = JSON.parse(e.data);
        document.getElementById('online-badge').textContent =
            `🟢 在线: ${data.players}`;
    };
}

window.addEventListener('hashchange', () => navigate(location.hash));
document.addEventListener('DOMContentLoaded', () => { connectSSE(); navigate(location.hash); });
```

---

## 子计划 D4：双数据库冗余（阶段 15）

### 任务 15.1：IDatabaseProvider 接口 + MirDB + MySQL 实现

**文件:**
- Create: `Server/Database/IDatabaseProvider.cs`
- Create: `Server/Database/Providers/MirDBProvider.cs`
- Create: `Server/Database/Providers/MySQLProvider.cs`

- [ ] **Step 1: 安装 MySQL NuGet**

```bash
cd Server
dotnet add package MySqlConnector
```

- [ ] **Step 2: 创建接口和实现类**

代码参考设计文档阶段 15.2-15.4。

---

### 任务 15.2：DualWriteRouter + DatabaseManager

**文件:**
- Create: `Server/Database/DualWriteRouter.cs`
- Create: `Server/Database/DatabaseManager.cs`

- [ ] **Step 1: DualWriteRouter**

```csharp
// Server/Database/DualWriteRouter.cs
namespace Server.Database
{
    public enum WriteMode { PrimaryOnly, SecondaryOnly, DualWrite }
    public enum ReadMode { Primary, Secondary, RoundRobin }

    public sealed class DualWriteRouter : IDatabaseProvider
    {
        private readonly IDatabaseProvider _primary;
        private readonly IDatabaseProvider _secondary;

        public WriteMode CurrentWriteMode { get; set; } = WriteMode.DualWrite;
        public ReadMode CurrentReadMode { get; set; } = ReadMode.Primary;

        public DualWriteRouter(IDatabaseProvider primary, IDatabaseProvider secondary)
        {
            _primary = primary;
            _secondary = secondary;
        }

        public async Task SaveAsync()
        {
            switch (CurrentWriteMode)
            {
                case WriteMode.PrimaryOnly:
                    await _primary.SaveAsync();
                    break;
                case WriteMode.SecondaryOnly:
                    await _secondary.SaveAsync();
                    break;
                case WriteMode.DualWrite:
                    try { await _primary.SaveAsync(); }
                    catch (Exception ex) { LogService.Log($"主库写入失败: {ex.Message}"); }
                    try { await _secondary.SaveAsync(); }
                    catch (Exception ex) { LogService.Log($"备库写入失败: {ex.Message}"); }
                    break;
            }
        }

        // ... 其余接口方法委托
    }
}
```

- [ ] **Step 2: DatabaseManager**

```csharp
// Server/Database/DatabaseManager.cs
namespace Server.Database
{
    public static class DatabaseManager
    {
        public static IDatabaseProvider Current { get; private set; } = null!;
        public static DualWriteRouter? Router { get; private set; }
        public static List<IDatabaseProvider> AvailableProviders { get; } = new();
        public static int SelectedProviderIndex { get; private set; }

        public static async Task InitializeAsync()
        {
            // 创建主库 MirDB
            var primary = new MirDBProvider("./datas/db");
            AvailableProviders.Add(primary);

            // 创建备库（如果配置了）
            if (!string.IsNullOrEmpty(Config.SecondaryDatabaseConnectionString))
            {
                var secondary = new MySQLProvider(
                    Config.SecondaryDatabaseHost,
                    Config.SecondaryDatabasePort,
                    Config.SecondaryDatabaseName,
                    Config.SecondaryDatabaseUser,
                    Config.SecondaryDatabasePassword
                );
                AvailableProviders.Add(secondary);

                Router = new DualWriteRouter(primary, secondary);
                Current = Router;
            }
            else
            {
                Current = primary;
            }

            await Current.ConnectAsync();
        }

        public static async Task<bool> SwitchProvider(int index)
        {
            if (index < 0 || index >= AvailableProviders.Count) return false;
            var newProvider = AvailableProviders[index];
            if (!await newProvider.PingAsync()) return false;

            await Current.SaveAsync();
            Current = newProvider;
            SelectedProviderIndex = index;
            LogService.Log($"数据库已切换至: {newProvider.Name}");
            return true;
        }
    }
}
```

---

### 任务 15.3：GM 命令 + Program.cs 集成

- [ ] **Step 1: 添加 @DB 系列命令**

```csharp
// Server/Commands/DatabaseCommands.cs
[Command("DB", MinLevel = AdminLevel.Admin, RequireGM = false)]
[Command("DB_SWITCH", MinLevel = AdminLevel.SuperAdmin, RequireGM = false)]
[Command("DB_SYNC", MinLevel = AdminLevel.SuperAdmin, RequireGM = false)]
[Command("DB_BACKUP", MinLevel = AdminLevel.Admin, RequireGM = false)]
[Command("DB_MODE", MinLevel = AdminLevel.SuperAdmin, RequireGM = false)]
```

- [ ] **Step 2: Program.cs 中初始化**

```csharp
// Program.cs
await DatabaseManager.InitializeAsync();
```

---

## Plan D 完成标准

- [x] H5 浏览器 WebSocket 连接可登录游戏
- [x] 微端资源按需下载
- [x] 移动端断线 3 分钟内可重连恢复会话
- [x] Login Server 可注册多个 Game Server
- [x] 跨服聊天互通
- [x] 全局排行榜可查询
- [x] Web 管理面板可管理脚本/物品/怪物/技能/GM命令/配置
- [x] SSE 实时推送在线数/TickRate/Zone 负载
- [x] 主库故障自动切备库
- [x] @DB 可查看状态并手动切换数据库

**总工作量:** 18天（9: 5天 + 10: 5天 + 14: 5天 + 15: 3天）

---

## Plan A-D 总览

| Plan | 阶段 | 工作量 | 前置 |
|------|------|--------|------|
| A | 0-3: 核心重构 | 4.5天 | — |
| B | 4-6: 架构+性能+可观测 | 9.5天 | A |
| C | 7-8,11-13: 可扩展性+游戏系统 | 17天 | A |
| D | 9-10,14-15: 多端+多服+Web+DB | 18天 | B(4), C(7) |

**总计 ~49 天**

**建议执行顺序:** A → (B, C 并行) → D

---

**Plan A-D 全部完成。**
