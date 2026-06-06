using System.Drawing;
using System.Threading.Channels;
using Library.SystemModels;
using Zircon.Server.Models;

namespace Server.Envir.MapZone
{
    /// <summary>
    /// 地图分区管理器 — 管理所有 Zone 的生命周期、地图分配和跨区通信
    /// </summary>
    public static class MapZoneManager
    {
        /// <summary>所有 Zone 实例</summary>
        public static MapZone[] Zones = Array.Empty<MapZone>();

        private static Dictionary<int, int> _mapToZone = new();
        private static Channel<CrossZoneMessage>[] _channels = Array.Empty<Channel<CrossZoneMessage>>();

        /// <summary>分区数量</summary>
        public static int ZoneCount => Zones.Length;

        /// <summary>
        /// 根据地图列表初始化分区
        /// </summary>
        public static void Initialize(MapInfo[] maps)
        {
            if (maps == null || maps.Length == 0)
            {
                LogService.Log("MapZone 初始化警告: 没有地图数据，创建默认单 Zone");
                Zones = new MapZone[1];
                _channels = new Channel<CrossZoneMessage>[1];
                _channels[0] = CreateChannel(0);
                Zones[0] = new MapZone(0, _channels[0]);
                _mapToZone = new Dictionary<int, int>();
                return;
            }

            // Zone 数量 = CPU核心数-1，最少2个最多8个
            int count = Math.Clamp(Environment.ProcessorCount - 1, 2, 8);
            Zones = new MapZone[count];
            _mapToZone = new Dictionary<int, int>(maps.Length);
            _channels = new Channel<CrossZoneMessage>[count];

            for (int i = 0; i < count; i++)
            {
                _channels[i] = CreateChannel(i);
                Zones[i] = new MapZone(i, _channels[i]);
            }

            // 均匀分配地图到 Zone（按地图索引取模）
            for (int i = 0; i < maps.Length; i++)
                _mapToZone[maps[i].Index] = i % count;

            LogService.Log($"MapZone 已初始化: {count} 个 Zone, {maps.Length} 张地图");
        }

        /// <summary>
        /// 创建带有限容量的 Channel
        /// </summary>
        private static Channel<CrossZoneMessage> CreateChannel(int zoneId)
        {
            return Channel.CreateBounded<CrossZoneMessage>(
                new BoundedChannelOptions(10000)
                {
                    FullMode = BoundedChannelFullMode.Wait,
                    SingleWriter = false,
                    SingleReader = true
                });
        }

        /// <summary>
        /// 获取地图对应的 Zone
        /// </summary>
        public static MapZone GetZone(int mapIndex)
        {
            if (!_mapToZone.TryGetValue(mapIndex, out int zoneId))
                return Zones.Length > 0 ? Zones[0] : null!;
            return Zones[zoneId];
        }

        /// <summary>
        /// 分配地图到 Zone（地图加载时调用）
        /// </summary>
        public static void AssignMap(Map map)
        {
            if (map?.Info == null) return;
            int zoneId = _mapToZone.GetValueOrDefault(map.Info.Index, 0);
            if (zoneId >= 0 && zoneId < Zones.Length)
                Zones[zoneId].Maps.Add(map);
        }

        /// <summary>
        /// 启动所有 Zone
        /// </summary>
        public static void StartAll()
        {
            foreach (var zone in Zones)
                zone.Start();
            LogService.Log($"所有 {Zones.Length} 个 MapZone 已启动");
        }

        /// <summary>
        /// 关闭所有 Zone
        /// </summary>
        public static void Shutdown()
        {
            foreach (var zone in Zones)
                zone.Stop();
        }

        /// <summary>
        /// 跨区传送玩家（异步 — 通过 Channel 发送消息到目标 Zone）
        /// </summary>
        public static async Task TransferPlayer(PlayerObject player, int targetMapIndex, Point location)
        {
            if (player?.CurrentMap?.Info == null) return;

            if (!_mapToZone.TryGetValue(player.CurrentMap.Info.Index, out int currentZone))
                currentZone = 0;
            if (!_mapToZone.TryGetValue(targetMapIndex, out int targetZone))
                targetZone = 0;

            // 从当前 Zone 移除
            var current = Zones[currentZone];
            lock (current.Players)
            {
                current.Players.Remove(player);
            }
            lock (current.ActiveObjects)
            {
                current.ActiveObjects.Remove(player);
            }
            player.DeActivate();

            // 同 Zone 传送：直接切换地图
            if (currentZone == targetZone)
            {
                player.CurrentMap = current.Maps.FirstOrDefault(m => m.Info.Index == targetMapIndex)
                                    ?? player.CurrentMap;
                player.CurrentLocation = location;
                lock (current.ActiveObjects)
                {
                    current.ActiveObjects.Add(player);
                }
                player.Activate();
                return;
            }

            // 跨 Zone 传送：通过 Channel 发送消息
            var msg = new CrossZoneMessage
            {
                Type = CrossZoneMessageType.PlayerArriving,
                Player = player,
                TargetMapIndex = targetMapIndex,
                TargetLocation = location
            };

            await _channels[targetZone].Writer.WriteAsync(msg);
        }

        /// <summary>
        /// 向所有 Zone 广播消息（不等待）
        /// </summary>
        public static void BroadcastToAll(CrossZoneMessageType type, string text)
        {
            var msg = new CrossZoneMessage { Type = type, Text = text };
            foreach (var channel in _channels)
                channel.Writer.TryWrite(msg);
        }

        /// <summary>
        /// 向指定 Zone 发送消息（不等待）
        /// </summary>
        public static void SendToZone(int mapIndex, CrossZoneMessage msg)
        {
            if (!_mapToZone.TryGetValue(mapIndex, out int zoneId))
                zoneId = 0;
            if (zoneId >= 0 && zoneId < _channels.Length)
                _channels[zoneId].Writer.TryWrite(msg);
        }
    }
}
