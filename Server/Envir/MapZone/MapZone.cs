using System.Collections.Concurrent;
using System.Drawing;
using System.Threading.Channels;
using Library;
using Library.Network;
using Zircon.Server.Models;
using S = Library.Network.ServerPackets;

namespace Server.Envir.MapZone
{
    /// <summary>
    /// 地图分区 — 每个 Zone 拥有独立线程，处理管辖地图中的所有对象
    /// </summary>
    public sealed class MapZone
    {
        /// <summary>Zone 编号</summary>
        public int ZoneId { get; }

        /// <summary>托管线程 ID</summary>
        public int ThreadId { get; private set; }

        /// <summary>本 Zone 管辖的地图列表</summary>
        public List<Map> Maps { get; } = new();

        /// <summary>本 Zone 的玩家列表</summary>
        public List<PlayerObject> Players { get; } = new();

        /// <summary>本 Zone 的活跃对象列表（含玩家、怪物、NPC 等）</summary>
        public List<MapObject> ActiveObjects { get; } = new();

        /// <summary>新连接队列（由主线程分发给各 Zone）</summary>
        public ConcurrentQueue<SConnection> NewConnections { get; } = new();

        private readonly Channel<CrossZoneMessage> _inbox;
        private volatile bool _running;

        /// <summary>每秒处理 tick 数（性能监控）</summary>
        public long TicksPerSecond;

        /// <summary>上一秒循环耗时</summary>
        public TimeSpan LastTickDuration;

        private readonly AIScheduler _aiScheduler = new();

        public MapZone(int zoneId, Channel<CrossZoneMessage> inbox)
        {
            ZoneId = zoneId;
            _inbox = inbox;
        }

        /// <summary>
        /// 启动 Zone 线程
        /// </summary>
        public void Start()
        {
            _running = true;
            Thread t = new(RunLoop) { IsBackground = true, Name = $"MapZone-{ZoneId}" };
            t.Start();
            ThreadId = t.ManagedThreadId;
        }

        /// <summary>
        /// Zone 主循环 — 处理本 Zone 所有对象的逻辑
        /// </summary>
        private void RunLoop()
        {
            // 设置专用 SynchronizationContext，用于异步回调归队
            SynchronizationContext.SetSynchronizationContext(
                new DedicatedThreadSynchronizationContext());

            DateTime nextSecond = DateTime.UtcNow.AddSeconds(1);
            int tickCount = 0;
            int lastIndex = 0;

            bool hasWork;

            while (_running)
            {
                hasWork = false;
                DateTime now = DateTime.UtcNow;
                tickCount++;

                try
                {
                    // 1. 新连接入队
                    while (NewConnections.TryDequeue(out var conn))
                    {
                        NetworkService.Connections.Add(conn);
                        hasWork = true;
                    }

                    // 2. 处理跨区消息（非阻塞读取）
                    while (_inbox.Reader.TryRead(out var msg))
                    {
                        HandleMessage(msg);
                        hasWork = true;
                    }

                    // 3. 处理本 Zone 的玩家
                    for (int i = Players.Count - 1; i >= 0; i--)
                    {
                        try { Players[i].StartProcess(); }
                        catch (Exception ex)
                        {
                            LogService.Log($"MapZone-{ZoneId} 玩家异常: [{Players[i].Name}] {ex.Message}");
                        }
                    }

                    // 4. 处理非玩家对象（怪物/NPC/物品等），时间片 5ms
                    DateTime loopTime = DateTime.UtcNow.AddMilliseconds(5);
                    if (lastIndex < 0) lastIndex = ActiveObjects.Count;

                    while (DateTime.UtcNow <= loopTime)
                    {
                        lastIndex--;
                        if (lastIndex >= ActiveObjects.Count) continue;
                        if (lastIndex < 0) break;

                        MapObject ob = ActiveObjects[lastIndex];
                        if (ob.Race == ObjectType.Player) continue;

                        // AI 调度：非高频怪物按间隔跳过
                        if (ob is MonsterObject monster && !_aiScheduler.ShouldProcess(monster))
                            continue;

                        try { ob.StartProcess(); }
                        catch (Exception ex)
                        {
                            LogService.Log($"MapZone-{ZoneId} 处理异常: [{ob.Name}]");
                            try { ob.Despawn(); }
                            catch
                            {
                                ActiveObjects.Remove(ob);
                                ob.Activated = false;
                            }
                        }
                    }

                    _aiScheduler.Tick();
                }
                catch (Exception ex)
                {
                    LogService.Log($"MapZone-{ZoneId} 循环异常: {ex.Message}");
                    File.AppendAllText("./datas/Errors.txt",
                        $"[{DateTime.UtcNow}] MapZone-{ZoneId}: {ex}\n");
                }

                // 每秒统计
                if (DateTime.UtcNow >= nextSecond)
                {
                    TicksPerSecond = tickCount;
                    LastTickDuration = DateTime.UtcNow - now;
                    tickCount = 0;
                    nextSecond = DateTime.UtcNow.AddSeconds(1);
                }

                // 无工作时休眠避免空转吃满 CPU
                if (!hasWork)
                    Thread.Sleep(1);
            }
        }

        /// <summary>
        /// 处理跨区消息
        /// </summary>
        private void HandleMessage(CrossZoneMessage msg)
        {
            switch (msg.Type)
            {
                case CrossZoneMessageType.PlayerArriving:
                    if (msg.Player != null)
                    {
                        Players.Add(msg.Player);
                        ActiveObjects.Add(msg.Player);
                        msg.Player.CurrentLocation = msg.TargetLocation;
                        msg.Player.Spawned = true;
                    }
                    break;

                case CrossZoneMessageType.GlobalShout:
                    foreach (var p in Players)
                        p.Enqueue(new S.Chat { Text = msg.Text ?? "", Type = MessageType.Shout });
                    break;

                case CrossZoneMessageType.ServerAnnouncement:
                    foreach (var p in Players)
                        p.Enqueue(new S.Chat { Text = msg.Text ?? "", Type = MessageType.Announcement });
                    break;

                case CrossZoneMessageType.Shutdown:
                    _running = false;
                    break;
            }
        }

        /// <summary>
        /// 停止 Zone 线程
        /// </summary>
        public void Stop()
        {
            _running = false;
        }
    }

    /// <summary>
    /// 专用 SynchronizationContext — 确保异步回调在 Zone 线程上执行
    /// </summary>
    internal sealed class DedicatedThreadSynchronizationContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback, object?)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state)
        {
            _queue.Enqueue((d, state));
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
