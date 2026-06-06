using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Library;
using Library.SystemModels;
using Server.Envir;
using Zircon.Server.Models.Bots.Chat;

namespace Zircon.Server.Models.Bots
{
    /// <summary>
    /// 假人管理器 — 管理所有假人的创建、销毁和自动调节
    /// </summary>
    public static class BotManager
    {
        /// <summary>当前活跃的假人列表</summary>
        public static readonly List<BotPlayer> ActiveBots = new();

        /// <summary>已加载的假人配置档案</summary>
        private static readonly Dictionary<string, BotProfile> _profiles = new();

        /// <summary>配置档案文件目录</summary>
        private const string ProfileDir = "./datas/bots/profiles/";

        /// <summary>目标假人数量（手动设置时使用）</summary>
        public static int TargetCount { get; private set; } = 10;

        /// <summary>是否开启自动调节</summary>
        public static bool AutoScale { get; private set; } = true;

        /// <summary>假人与真实玩家的比例（AutoScale 模式下）</summary>
        public static float BotToPlayerRatio { get; private set; } = 1.5f;

        /// <summary>上次自动调节时间</summary>
        private static DateTime _lastScaleTime = DateTime.MinValue;

        /// <summary>自动调节间隔（秒）</summary>
        private const int ScaleIntervalSeconds = 60;

        /// <summary>是否已初始化</summary>
        private static bool _initialized = false;

        /// <summary>
        /// 初始化假人管理器 — 加载配置档案和聊天模板
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            // 加载聊天模板
            ChatService.LoadTemplates();

            // 加载配置档案
            LoadProfiles();

            // 恢复上次的假人设置
            LoadSettings();
            if (TargetCount > 0)
                SpawnBots(TargetCount);

            LogService.Log($"[假人系统] 初始化完成, 已加载 {_profiles.Count} 个配置档案, 目标数量: {TargetCount}");
        }

        /// <summary>从 JSON 文件加载配置档案</summary>
        private static void LoadProfiles()
        {
            _profiles.Clear();

            if (!Directory.Exists(ProfileDir))
            {
                LogService.Log($"[假人配置] 目录不存在: {ProfileDir}");
                return;
            }

            foreach (var file in Directory.GetFiles(ProfileDir, "*.json"))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    // 使用 System.Text.Json 反序列化
                    var profile = System.Text.Json.JsonSerializer.Deserialize<BotProfile>(json);
                    if (profile != null && !string.IsNullOrEmpty(profile.Name))
                    {
                        _profiles[profile.Name] = profile;
                        LogService.Log($"[假人配置] 加载档案: {profile.Name}");
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"[假人配置] 加载失败: {file} - {ex.Message}");
                }
            }

            // 如果没有加载到任何配置，创建默认配置
            if (_profiles.Count == 0)
            {
                CreateDefaultProfile();
            }
        }

        /// <summary>创建默认配置档案（确保至少有一个可用配置）</summary>
        private static void CreateDefaultProfile()
        {
            var defaultProfile = new BotProfile
            {
                Name = "默认冒险者",
                MinLevel = 20,
                MaxLevel = 60,
                ActiveMaps = new List<string> { "比奇城", "银杏谷", "盟重省" },
                BehaviorWeights = new Dictionary<BotBehaviorType, int>
                {
                    { BotBehaviorType.Grind, 40 },
                    { BotBehaviorType.Idle, 25 },
                    { BotBehaviorType.Explore, 15 },
                    { BotBehaviorType.Farm, 10 },
                    { BotBehaviorType.PK, 5 },
                    { BotBehaviorType.Trade, 5 }
                }
            };
            _profiles[defaultProfile.Name] = defaultProfile;
            LogService.Log($"[假人配置] 创建默认配置档案: {defaultProfile.Name}");
        }

        /// <summary>获取所有可用配置档案</summary>
        public static List<BotProfile> GetProfiles()
        {
            return _profiles.Values.ToList();
        }

        /// <summary>根据名称获取配置档案</summary>
        public static BotProfile GetProfile(string name)
        {
            _profiles.TryGetValue(name, out var profile);
            return profile;
        }

        /// <summary>
        /// Tick — 在主循环中周期调用，用于自动调节假人数量
        /// </summary>
        public static void Tick()
        {
            if (!_initialized) return;

            if (SEnvir.Now < _lastScaleTime.AddSeconds(ScaleIntervalSeconds)) return;
            _lastScaleTime = SEnvir.Now;

            if (!AutoScale) return;

            // 计算真实玩家人数（排除 GM）
            int realPlayerCount = 0;
            foreach (var player in SEnvir.Players)
            {
                if (player.GameMaster) continue;
                if (player.Character?.Account == null) continue;
                realPlayerCount++;
            }

            int targetCount = (int)(realPlayerCount * BotToPlayerRatio);
            targetCount = Math.Max(1, Math.Min(targetCount, 200)); // 上限200

            int currentBotCount = ActiveBots.Count;

            if (currentBotCount < targetCount)
            {
                int spawnCount = targetCount - currentBotCount;
                SpawnBots(spawnCount);
            }
            else if (currentBotCount > targetCount + 5) // 留5个缓冲避免频繁波动
            {
                int despawnCount = currentBotCount - targetCount;
                DespawnBots(despawnCount);
            }
        }

        /// <summary>
        /// 创建指定数量的假人 — 随机选择画像和地图
        /// </summary>
        public static void SpawnBots(int count)
        {
            if (count <= 0) return;
            if (_profiles.Count == 0)
            {
                LoadProfiles();
                if (_profiles.Count == 0) return;
            }

            var profiles = _profiles.Values.ToList();
            int spawned = 0;

            for (int i = 0; i < count; i++)
            {
                // 随机选择一个配置档案
                var profile = profiles[SEnvir.Random.Next(profiles.Count)];

                // 创建假人
                var bot = BotPlayer.Create(profile);

                // 选择地图
                var map = ChooseMap(profile);
                if (map == null) continue;

                // 选择出生点（在地图有效单元格中随机选取）
                var spawnPoint = map.GetRandomLocation();
                if (spawnPoint == Point.Empty) continue;

                // 将假人生成在地图上
                if (!bot.Spawn(map.Info, spawnPoint))
                {
                    continue;
                }

                ActiveBots.Add(bot);
                spawned++;
            }

            if (spawned > 0)
            {
                LogService.Log($"[假人系统] 生成了 {spawned} 个假人, 当前总数: {ActiveBots.Count}");
            }
        }

        /// <summary>根据配置档案选择合适的地图</summary>
        private static Map ChooseMap(BotProfile profile)
        {
            // 从配置的活动地图列表中选取
            if (profile.ActiveMaps == null || profile.ActiveMaps.Count == 0)
                return null;

            // 随机打乱顺序尝试
            var shuffled = profile.ActiveMaps.OrderBy(_ => SEnvir.Random.Next()).ToList();

            foreach (var mapName in shuffled)
            {
                // 按描述搜索地图
                var mapInfo = SEnvir.MapInfoList.Binding.FirstOrDefault(
                    x => x.Description.Contains(mapName) || x.FileName.Contains(mapName));
                if (mapInfo == null) continue;

                if (SEnvir.Maps.TryGetValue(mapInfo, out var map))
                {
                    if (map.ValidCells.Count > 0)
                        return map;
                }
            }

            // 回退：随机选一个有人在地图
            foreach (var kv in SEnvir.Maps)
            {
                if (kv.Value.ValidCells.Count > 0)
                    return kv.Value;
            }

            return null;
        }

        /// <summary>移除指定数量的假人（从列表末尾移除）</summary>
        public static void DespawnBots(int count)
        {
            if (count <= 0 || ActiveBots.Count == 0) return;

            int removed = 0;
            for (int i = ActiveBots.Count - 1; i >= 0 && removed < count; i--)
            {
                var bot = ActiveBots[i];
                if (bot != null && bot.Node != null)
                {
                    bot.Despawn();
                    removed++;
                }
                // ActiveBots.Remove 在 bot.Despawn -> OnDespawned 中执行
            }

            // 清理残留
            ActiveBots.RemoveAll(b => b == null || b.Node == null);

            LogService.Log($"[假人系统] 移除了 {removed} 个假人, 当前总数: {ActiveBots.Count}");
        }

        /// <summary>清除所有假人</summary>
        public static void ClearAllBots()
        {
            DespawnBots(ActiveBots.Count);
        }

        /// <summary>设置目标假人数量（关闭自动调节时有效）</summary>
        public static void SetTargetCount(int count)
        {
            TargetCount = Math.Max(0, Math.Min(count, 500));
            AutoScale = false;
            SaveSettings();

            int current = ActiveBots.Count;
            if (current < TargetCount)
            {
                SpawnBots(TargetCount - current);
            }
            else if (current > TargetCount)
            {
                DespawnBots(current - TargetCount);
            }
        }

        /// <summary>设置自动调节模式</summary>
        public static void SetAutoScale(bool enabled)
        {
            AutoScale = enabled;
            SaveSettings();
        }

        private static void SaveSettings()
        {
            try
            {
                var dir = "./datas/bots/";
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "settings.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { TargetCount, AutoScale, BotToPlayerRatio }));
            }
            catch { }
        }

        private static void LoadSettings()
        {
            try
            {
                var path = "./datas/bots/settings.json";
                if (!File.Exists(path)) return;
                var json = File.ReadAllText(path);
                var settings = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
                if (settings.TryGetProperty("targetCount", out var tc)) TargetCount = tc.GetInt32();
                if (settings.TryGetProperty("autoScale", out var auto)) AutoScale = auto.GetBoolean();
                if (settings.TryGetProperty("botToPlayerRatio", out var ratio)) BotToPlayerRatio = (float)ratio.GetDouble();
            }
            catch { }
        }

        /// <summary>设置自动调节模式</summary>
        public static void SetAutoScale(bool enabled)
        {
            AutoScale = enabled;
            if (enabled)
            {
                _lastScaleTime = DateTime.MinValue; // 立即触发调节
            }
        }

        /// <summary>设置假人与玩家比例</summary>
        public static void SetBotToPlayerRatio(float ratio)
        {
            BotToPlayerRatio = Math.Max(0.1f, Math.Min(ratio, 10.0f));
        }

        /// <summary>获取假人状态信息</summary>
        public static string GetStatus()
        {
            int alive = 0;
            int totalLevel = 0;
            foreach (var bot in ActiveBots)
            {
                if (bot != null && !bot.Dead) alive++;
                if (bot != null) totalLevel += bot.Level;
            }

            int avgLevel = ActiveBots.Count > 0 ? totalLevel / ActiveBots.Count : 0;

            return $"假人总数: {ActiveBots.Count} | 存活: {alive} | 平均等级: {avgLevel} | " +
                   $"自动调节: {(AutoScale ? "开启" : "关闭")} | 比例: {BotToPlayerRatio:F1} | " +
                   $"目标数量: {TargetCount}";
        }
    }
}
