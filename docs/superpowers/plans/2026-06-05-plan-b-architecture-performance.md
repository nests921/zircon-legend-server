# Plan B: 架构升级 + 性能 + 可观测性（阶段 4-6）

> **对于 agentic workers:** 使用 superpowers:subagent-driven-development 或 superpowers:executing-plans 按任务逐步实施。

**目标:** MapZone 多线程分区架构、对象池/视野增量/AI分级性能优化、Serilog 结构化日志 + 指标端点

**架构:** 单线程大循环 → MapZone 多线程（每 N 张地图一个 Zone，区内单线程无锁）。Channel<T> 跨区通信。AsyncDatabaseWriter 异步批量 DB 写入。SocketAsyncEventArgs 池化网络 I/O。

**技术栈:** C# / .NET 8 / System.Threading.Channels / System.Buffers / Serilog / SocketAsyncEventArgs

**前置:** Plan A 完成

---

### 任务 4.0：创建 MapZone 基础设施目录

**文件:**
- Create: `Server/Envir/MapZone/` (目录)

```bash
mkdir -p "G:\传奇\传奇3\Server\zircon-legend-server-main\Server\Envir\MapZone"
```

---

### 任务 4.1：实现 CrossZoneMessage

**文件:**
- Create: `Server/Envir/MapZone/CrossZoneMessage.cs`

- [ ] **Step 1: 创建消息定义**

```csharp
// Server/Envir/MapZone/CrossZoneMessage.cs
using System.Drawing;

namespace Server.Envir.MapZone
{
    public enum CrossZoneMessageType
    {
        PlayerArriving,
        PlayerDeparting,
        GlobalShout,
        GuildChat,
        Whisper,
        MailDeliver,
        AuctionBid,
        ServerAnnouncement,
        ConquestUpdate,
        Shutdown,
    }

    public sealed class CrossZoneMessage
    {
        public CrossZoneMessageType Type;
        public PlayerObject? Player;
        public string? Text;
        public int TargetMapIndex;
        public Point TargetLocation;
        public object? Data;
    }
}
```

- [ ] **Step 2: 编译验证**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error (仅新增文件，无破坏性修改)
```

---

### 任务 4.2：实现 MapZone

**文件:**
- Create: `Server/Envir/MapZone/MapZone.cs`

- [ ] **Step 1: 创建 MapZone.cs**

```csharp
// Server/Envir/MapZone/MapZone.cs
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Server.Envir.MapZone
{
    public sealed class MapZone
    {
        public int ZoneId { get; }
        public int ThreadId { get; private set; }

        public List<Map> Maps { get; } = new();
        public List<PlayerObject> Players { get; } = new();
        public List<MapObject> ActiveObjects { get; } = new();
        public ConcurrentQueue<SConnection> NewConnections { get; } = new();

        private readonly Channel<CrossZoneMessage> _inbox;
        private volatile bool _running;
        private readonly CancellationTokenSource _cts = new();

        public long TicksPerSecond;
        public TimeSpan LastTickDuration;

        public MapZone(int zoneId, Channel<CrossZoneMessage> inbox)
        {
            ZoneId = zoneId;
            _inbox = inbox;
        }

        public void Start()
        {
            _running = true;
            Thread t = new(RunLoop) { IsBackground = true, Name = $"MapZone-{ZoneId}" };
            t.Start();
            ThreadId = t.ManagedThreadId;
        }

        private void RunLoop()
        {
            SynchronizationContext.SetSynchronizationContext(
                new DedicatedThreadSynchronizationContext());

            DateTime nextSecond = DateTime.UtcNow.AddSeconds(1);
            int tickCount = 0;
            int lastIndex = 0;

            while (_running)
            {
                DateTime now = DateTime.UtcNow;
                SEnvir.Now = now;
                tickCount++;

                try
                {
                    // 1. 新连接入队
                    DrainNewConnections();

                    // 2. 跨区消息（非阻塞）
                    DrainMessages();

                    // 3. 处理连接
                    for (int i = NetworkService.Connections.Count - 1; i >= 0; i--)
                    {
                        if (i >= NetworkService.Connections.Count) break;
                        try { NetworkService.Connections[i].Process(); }
                        catch (Exception ex) { LogService.Log(ex); }
                    }

                    // 4. 处理玩家
                    for (int i = Players.Count - 1; i >= 0; i--)
                    {
                        try { Players[i].StartProcess(); }
                        catch (Exception ex) { LogService.Log(ex); }
                    }

                    // 5. 处理怪物/NPC（时间片预算 5ms）
                    DateTime loopTime = DateTime.UtcNow.AddMilliseconds(5);
                    if (lastIndex < 0) lastIndex = ActiveObjects.Count;

                    while (DateTime.UtcNow <= loopTime)
                    {
                        lastIndex--;
                        if (lastIndex >= ActiveObjects.Count) continue;
                        if (lastIndex < 0) break;

                        MapObject ob = ActiveObjects[lastIndex];
                        if (ob.Race == ObjectType.Player) continue;

                        try { ob.StartProcess(); }
                        catch (Exception ex)
                        {
                            LogService.Log($"处理地图元素异常: [{ob.Name}-{ob.Race}]");
                            LogService.Log(ex);
                            try { ob.Despawn(); }
                            catch { ActiveObjects.Remove(ob); ob.Activated = false; }
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"MapZone-{ZoneId} 循环异常: {ex.Message}");
                }

                if (now >= nextSecond)
                {
                    TicksPerSecond = tickCount;
                    tickCount = 0;
                    nextSecond = now.AddSeconds(1);
                }
            }
        }

        private void DrainNewConnections()
        {
            while (NewConnections.TryDequeue(out var conn))
            {
                NetworkService.Connections.Add(conn);
            }
        }

        private void DrainMessages()
        {
            while (_inbox.Reader.TryRead(out var msg))
            {
                switch (msg.Type)
                {
                    case CrossZoneMessageType.PlayerArriving:
                        if (msg.Player != null)
                        {
                            Players.Add(msg.Player);
                            ActiveObjects.Add(msg.Player);
                            msg.Player.Spawned = true;
                        }
                        break;
                    case CrossZoneMessageType.GlobalShout:
                        foreach (var p in Players)
                            p.Enqueue(new S.Chat { Message = msg.Text ?? "", Type = ChatType.Shout });
                        break;
                    case CrossZoneMessageType.ServerAnnouncement:
                        foreach (var p in Players)
                            p.Enqueue(new S.Announcement { Message = msg.Text ?? "" });
                        break;
                    case CrossZoneMessageType.Shutdown:
                        _running = false;
                        _cts.Cancel();
                        break;
                }
            }
        }

        public void Stop()
        {
            _running = false;
            _cts.Cancel();
        }
    }

    /// <summary>
    /// 专有线程同步上下文 — 保证所有 Post/Send 在同一线程执行
    /// </summary>
    internal sealed class DedicatedThreadSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback, object?)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            _queue.Enqueue((d, state));
        }

        public override void Send(SendOrPostCallback d, object? state)
        {
            d(state);
        }

        public void Drain()
        {
            while (_queue.TryDequeue(out var item))
            {
                try { item.Item1(item.Item2); }
                catch (Exception ex) { LogService.Log(ex); }
            }
        }
    }
}
```

- [ ] **Step 2: 编译验证**

```bash
dotnet build "Zircon Server.sln"
```

---

### 任务 4.3：实现 MapZoneManager

**文件:**
- Create: `Server/Envir/MapZone/MapZoneManager.cs`
- Modify: `Server/Envir/SEnvir.cs` (EnvirLoop 改为委派给 MapZoneManager)

- [ ] **Step 1: 创建 MapZoneManager.cs**

```csharp
// Server/Envir/MapZone/MapZoneManager.cs
using System.Threading.Channels;

namespace Server.Envir.MapZone
{
    public static class MapZoneManager
    {
        public static MapZone[] Zones = Array.Empty<MapZone>();
        private static Dictionary<int, int> _mapToZone = new(); // MapIndex → ZoneId
        private static Channel<CrossZoneMessage>[] _channels = Array.Empty<Channel<CrossZoneMessage>>();
        private static int _zoneCount;

        public static void Initialize(MapInfo[] maps)
        {
            _zoneCount = Math.Clamp(Environment.ProcessorCount - 1, 2, Math.Max(maps.Length, 2));
            Zones = new MapZone[_zoneCount];
            _mapToZone = new Dictionary<int, int>();
            _channels = new Channel<CrossZoneMessage>[_zoneCount];

            for (int i = 0; i < _zoneCount; i++)
            {
                _channels[i] = Channel.CreateBounded<CrossZoneMessage>(
                    new BoundedChannelOptions(10000)
                    {
                        FullMode = BoundedChannelFullMode.Wait,
                        SingleWriter = false,
                        SingleReader = true
                    });

                Zones[i] = new MapZone(i, _channels[i]);
            }

            // 均匀分配地图到 Zone
            for (int i = 0; i < maps.Length; i++)
            {
                int zoneId = i % _zoneCount;
                _mapToZone[maps[i].Index] = zoneId;
                Zones[zoneId].Maps.Add(new Map(maps[i]));
            }

            LogService.Log($"MapZone 已初始化: {_zoneCount} 个 Zone, 共 {maps.Length} 张地图");
        }

        public static void StartAll()
        {
            foreach (var zone in Zones)
                zone.Start();
            LogService.Log($"所有 MapZone 已启动");
        }

        public static MapZone GetZone(int mapIndex)
        {
            return Zones[_mapToZone[mapIndex]];
        }

        public static Task TransferPlayer(PlayerObject player, int targetMapIndex, Point location)
        {
            int currentZone = _mapToZone[player.CurrentMap.Info.Index];
            int targetZone = _mapToZone[targetMapIndex];

            var current = Zones[currentZone];
            current.Players.Remove(player);
            current.ActiveObjects.Remove(player);
            player.DeActivate();

            if (currentZone == targetZone)
            {
                player.CurrentMap = current.Maps.First(m => m.Info.Index == targetMapIndex);
                player.CurrentLocation = location;
                current.ActiveObjects.Add(player);
                player.Activate();
                return Task.CompletedTask;
            }

            var msg = new CrossZoneMessage
            {
                Type = CrossZoneMessageType.PlayerArriving,
                Player = player,
                TargetMapIndex = targetMapIndex,
                TargetLocation = location
            };

            return _channels[targetZone].Writer.WriteAsync(msg).AsTask();
        }

        public static void Shutdown()
        {
            foreach (var zone in Zones)
                zone.Stop();
        }
    }
}
```

- [ ] **Step 2: 修改 SEnvir.EnvirLoop()**

```csharp
// SEnvir.cs — 替换 EnvirLoop() 为简化版本:
public static void EnvirLoop()
{
    Now = Time.Now;
    
    // 初始化 MapZone
    MapZoneManager.Initialize(DatabaseService.MapInfoList.Binding.ToArray());
    
    // 加载地图数据到各 Zone
    foreach (var zone in MapZoneManager.Zones)
    {
        foreach (var map in zone.Maps)
        {
            map.Load();
            map.Setup();
        }
    }
    
    // 创建 NPC/刷怪点（分配到对应 Zone）
    foreach (var map in Maps.Values)
    {
        var zone = MapZoneManager.GetZone(map.Info.Index);
        // 将 map 的 NPC/Spawn 添加到 zone.ActiveObjects
    }
    
    NetworkService.Start();
    WebServerService.Start();
    
    Started = NetworkService.NetworkStarted;
    
    // 启动所有 Zone
    MapZoneManager.StartAll();
    
    LogService.Log($"加载耗时: {Functions.ToString(Time.Now - Now, true)}");
    
    // 主线程等待 + 定期 DB 保存
    DateTime dbTime = Time.Now + Config.DBSaveDelay;
    
    while (Started)
    {
        Thread.Sleep(100);
        
        if (Time.Now >= dbTime)
        {
            dbTime = Time.Now + Config.DBSaveDelay;
            DatabaseService.Save();
        }
    }
    
    MapZoneManager.Shutdown();
}
```

- [ ] **Step 3: 将所有 EnvirLoop 中的 Players/Connections/ActiveObjects 操作适配为新模型**

关键修改点：
- `SEnvir.Players[i].StartProcess()` → 各方 Zone.Players 各自处理（已在 Zone.RunLoop 中）
- `SEnvir.Connections[i].Process()` → 由 Zone 0 专门处理网络（或在 NetworkService 中处理）
- `SEnvir.ActiveObjects[lastindex].StartProcess()` → 各方 Zone.ActiveObjects 各自处理

- [ ] **Step 4: 编译验证 + 提交**

---

### 任务 4.4：实现异步数据库写入

**文件:**
- Create: `Server/Database/AsyncDatabaseWriter.cs`

```csharp
// Server/Database/AsyncDatabaseWriter.cs
using System.Threading.Channels;

namespace Server.Database
{
    public sealed class AsyncDatabaseWriter : IDisposable
    {
        private readonly Channel<Action<Session>> _writeQueue;
        private readonly Session _session;
        private readonly CancellationTokenSource _cts = new();
        private readonly Thread _workerThread;

        public AsyncDatabaseWriter(Session session)
        {
            _session = session;
            _writeQueue = Channel.CreateBounded<Action<Session>>(
                new BoundedChannelOptions(50000)
                {
                    FullMode = BoundedChannelFullMode.Wait,
                    SingleWriter = false,
                    SingleReader = true
                });

            _workerThread = new Thread(ProcessQueue) { IsBackground = true, Name = "DBWriter" };
            _workerThread.Start();
        }

        public ValueTask EnqueueWrite(Action<Session> writeAction)
        {
            return _writeQueue.Writer.WriteAsync(writeAction, _cts.Token);
        }

        private void ProcessQueue()
        {
            var batch = new List<Action<Session>>(500);

            while (!_cts.IsCancellationRequested)
            {
                batch.Clear();
                try
                {
                    while (batch.Count < 500 && _writeQueue.Reader.TryRead(out var action))
                        batch.Add(action);

                    if (batch.Count > 0)
                    {
                        DateTime start = DateTime.UtcNow;
                        foreach (var action in batch)
                            action(_session);
                        _session.Save(false);
                        _session.Commit();
                        long ms = (DateTime.UtcNow - start).Ticks / TimeSpan.TicksPerMillisecond;
                        if (ms > 100)
                            LogService.Log($"DB批量写入: {batch.Count} 条, 耗时 {ms}ms");
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { LogService.Log($"DB写入异常: {ex.Message}"); }

                Thread.Sleep(1);
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _workerThread.Join(5000);
        }
    }
}
```

- [ ] **Step: 修改 DatabaseService.Save() 使用 AsyncDatabaseWriter**

```csharp
// 在 DatabaseService 中:
private static AsyncDatabaseWriter? _asyncWriter;

public static void Save()
{
    // 当前阻塞式 Save → 改为入队异步写入
    _asyncWriter?.EnqueueWrite(session => { /* 原有的 Save 逻辑 */ });
}
```

---

### 任务 4.5：SocketAsyncEventArgs 池化网络层（可选渐进）

**文件:**
- Create: `Server/Network/SocketPool.cs`
- Modify: `Server/Envir/Services/NetworkService.cs`

预留：在 Plan B 中做好接口预留，实际切换放到性能优化阶段（阶段 5）结合压测数据决定。

---

### 任务 5.1：实现通用对象池

**文件:**
- Create: `Server/Common/Pooling/ObjectPool.cs`

```csharp
// Server/Common/Pooling/ObjectPool.cs
using System.Runtime.CompilerServices;

namespace Server.Common.Pooling
{
    public interface IPoolable { void Reset(); }

    public sealed class ObjectPool<T> where T : class, IPoolable, new()
    {
        private readonly T?[] _items;
        private readonly int _capacity;

        public ObjectPool(int capacity = 256)
        {
            _capacity = capacity;
            _items = new T?[capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Rent()
        {
            for (int i = 0; i < _capacity; i++)
            {
                var item = Interlocked.Exchange(ref _items[i], null);
                if (item != null) { item.Reset(); return item; }
            }
            return new T();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Return(T item)
        {
            for (int i = 0; i < _capacity; i++)
            {
                if (Interlocked.CompareExchange(ref _items[i], item, null) == null)
                    return;
            }
        }
    }
}
```

- [ ] **Step: 编译验证**

---

### 任务 5.2：DelayedAction 改为结构体

**文件:**
- Modify: `Server/Models/DelayedAction.cs`

```csharp
// 从 class 改为 readonly struct
public readonly struct DelayedAction
{
    public readonly DateTime Time;
    public readonly ActionType Type;
    public readonly int IntArg1;
    public readonly int IntArg2;
    public readonly int IntArg3;
    public readonly object? ObjArg;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DelayedAction(DateTime time, ActionType type,
        int arg1 = 0, int arg2 = 0, int arg3 = 0, object? obj = null)
    {
        Time = time; Type = type;
        IntArg1 = arg1; IntArg2 = arg2; IntArg3 = arg3; ObjArg = obj;
    }
}
```

- [ ] **Step: 修改 ActionList 相关代码**

`MapObject.ActionList` 从 `List<DelayedAction>` 改为 `List<DelayedAction>`（值类型列表），调整 `ProcessAction(ac)` 中的 `ac.Data[index]` 引用为 `ac.IntArg1/2/3`。

---

### 任务 5.3：实现 AI 调度器

**文件:**
- Create: `Server/Envir/AIScheduler.cs`

```csharp
// Server/Envir/AIScheduler.cs
namespace Server.Envir
{
    public enum AIFrequency { High, Medium, Low, Idle }

    public sealed class AIScheduler
    {
        private int _tickCount;
        private static readonly Dictionary<AIFrequency, int> _intervals = new()
        {
            { AIFrequency.High, 1 },
            { AIFrequency.Medium, 3 },
            { AIFrequency.Low, 10 },
            { AIFrequency.Idle, 30 },
        };

        public bool ShouldProcess(MonsterObject monster)
        {
            AIFrequency freq = monster.Info.AIFrequency;
            if (freq == AIFrequency.Idle && monster.NearByPlayers.Count == 0)
                return false;
            return _tickCount % _intervals[freq] == 0;
        }

        public void Tick() { _tickCount++; }
    }
}
```

- [ ] **Step: 在 MapZone.RunLoop 中集成**

```csharp
// MapZone.RunLoop 中:
private readonly AIScheduler _aiScheduler = new();

// 处理 ActiveObjects 时:
foreach (var ob in ActiveObjects)
{
    if (ob is MonsterObject monster)
    {
        if (!_aiScheduler.ShouldProcess(monster)) continue;
    }
    ob.StartProcess();
}
_aiScheduler.Tick();
```

---

### 任务 5.4：视野更新增量

**文件:**
- Create: `Server/Envir/DirtyVisionTracker.cs`

```csharp
// Server/Envir/DirtyVisionTracker.cs
namespace Server.Envir
{
    public sealed class DirtyVisionTracker
    {
        private readonly Dictionary<PlayerObject, uint> _lastHash = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasChanged(PlayerObject player, List<MapObject> visible)
        {
            uint hash = 0;
            for (int i = 0; i < visible.Count; i++)
                hash = ((hash << 5) + hash) ^ visible[i].ObjectID;

            if (_lastHash.TryGetValue(player, out uint old) && old == hash)
                return false;

            _lastHash[player] = hash;
            return true;
        }
    }
}
```

---

### 任务 6.1：集成 Serilog

**文件:**
- Modify: `Server/Program.cs`
- Modify: `Server/Server.csproj`

- [ ] **Step 1: 添加 NuGet 包**

```bash
cd "G:\传奇\传奇3\Server\zircon-legend-server-main\Server"
dotnet add package Serilog
dotnet add package Serilog.Sinks.Console
dotnet add package Serilog.Sinks.File
```

- [ ] **Step 2: 修改 Program.cs**

```csharp
using Serilog;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:yyyy-MM-dd HH:mm:ss}] [{Level}] {Message}{NewLine}{Exception}")
    .WriteTo.File("./datas/logs/server-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30)
    .WriteTo.File("./datas/logs/chat-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7)
    .CreateLogger();

// 替换 LogService.Log() 实现:
// public static void Log(string message) => Serilog.Log.Information(message);
```

- [ ] **Step 3: 替换所有 LogService.Log() 调用为结构化日志**

将关键日志点的字符串拼接改为结构化：
```csharp
// 旧: LogService.Log($"网络已启动.");
// 新: Log.Information("网络已启动，端口: {Port}", Config.Port);
```

---

### 任务 6.2：指标采集与健康检查端点

**文件:**
- Create: `Server/Envir/GameMetrics.cs`
- Modify: `Server/WebApi/WebApiStartup.cs` (注册新端点)

- [ ] **Step 1: 创建 GameMetrics.cs**

```csharp
// Server/Envir/GameMetrics.cs
namespace Server.Envir
{
    public static class GameMetrics
    {
        public static long TicksPerSecond;
        public static long ObjectsProcessed;
        public static int OnlinePlayers => SEnvir.Players.Count;
        public static long GCMemory => GC.GetTotalMemory(false);
        public static int Gen0GC => GC.CollectionCount(0);
        public static int Gen2GC => GC.CollectionCount(2);
        public static long BytesSentPerSec => NetworkService.UploadSpeed;
        public static long BytesReceivedPerSec => NetworkService.DownloadSpeed;
    }
}
```

- [ ] **Step 2: 在 WebAPI 中添加健康检查端点**

```csharp
// 在 WebApiStartup.MapEndpoints() 中添加:
app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    timestamp = DateTime.UtcNow,
    uptime_seconds = (DateTime.UtcNow - SEnvir.StartTime).TotalSeconds
}));

app.MapGet("/health/metrics", () => Results.Ok(new
{
    server = new { uptime = (DateTime.UtcNow - SEnvir.StartTime).TotalSeconds },
    zones = MapZoneManager.Zones.Select(z => new
    {
        id = z.ZoneId,
        players = z.Players.Count,
        objects = z.ActiveObjects.Count,
        ticks_per_sec = z.TicksPerSecond,
        last_tick_ms = z.LastTickDuration.TotalMilliseconds
    }),
    memory = new
    {
        gc_heap_mb = GC.GetTotalMemory(false) / (1024 * 1024),
        gen0 = GC.CollectionCount(0),
        gen1 = GC.CollectionCount(1),
        gen2 = GC.CollectionCount(2)
    },
    network = new
    {
        connections = NetworkService.Connections.Count,
        dl_bytes_per_sec = NetworkService.DownloadSpeed,
        ul_bytes_per_sec = NetworkService.UploadSpeed
    }
}));
```

- [ ] **Step 3: 编译验证 + 提交**

---

## Plan B 完成标准

- [x] MapZoneManager 管理多个 Zone，Zone 独立线程运行
- [x] 跨区消息通过 Channel<T> 传递
- [x] DB 写入异步队列化
- [x] DelayedAction 值类型化
- [x] AI 分级调度
- [x] 视野增量更新
- [x] Serilog 结构化日志
- [x] /health 和 /health/metrics 端点可访问

**总工作量:** ~9.5 天

---

**Plan B 结束。通过后进入 Plan C（阶段 7-8, 11-13）：可扩展性 + 假人 + 阵营 + 城堡 + 英雄。**
