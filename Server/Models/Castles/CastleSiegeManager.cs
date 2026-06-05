using System.Drawing;
using System.IO;
using System.Text.Json;
using Library;
using Server.DBModels;
using Server.Envir;
using Library.Network;
using Library.Network.ServerPackets;
using S = Library.Network.ServerPackets;

namespace Zircon.Server.Models.Castles
{
    /// <summary>
    /// 多城堡攻城系统管理器
    /// </summary>
    public static class CastleSiegeManager
    {
        /// <summary>城堡定义字典 CastleId -> CastleDefinition</summary>
        public static readonly Dictionary<int, CastleDefinition> Castles = new();

        /// <summary>城堡所有者字典 CastleId -> GuildId (DBObject.Index)</summary>
        public static readonly Dictionary<int, int> CastleOwners = new();

        /// <summary>进行中的攻城战 CastleId -> CastleSiege</summary>
        public static readonly Dictionary<int, CastleSiege> ActiveSieges = new();

        /// <summary>下次攻城检查时间缓存</summary>
        private static DateTime _nextScheduleCheck = DateTime.MinValue;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new PointJsonConverter() }
        };

        private static bool _initialized = false;

        /// <summary>
        /// 初始化城堡系统：加载配置、同步数据库所有者
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            string configDir = Path.Combine(Directory.GetCurrentDirectory(), "datas", "castles");
            if (!Directory.Exists(configDir))
            {
                LogService.Log($"[城堡系统] 配置目录不存在: {configDir}");
                return;
            }

            string[] files = Directory.GetFiles(configDir, "*.json");
            LogService.Log($"[城堡系统] 发现 {files.Length} 个城堡配置文件");

            foreach (string file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var castle = JsonSerializer.Deserialize<CastleDefinition>(json, JsonOptions);
                    if (castle == null)
                    {
                        LogService.Log($"[城堡系统] 解析失败: {file}");
                        continue;
                    }

                    // 初始化城门血量
                    foreach (var gate in castle.Gates)
                        gate.CurrentHP = gate.MaxHP;

                    Castles[castle.CastleId] = castle;
                    LogService.Log($"[城堡系统] 加载城堡: {castle.Name} (ID={castle.CastleId})");
                }
                catch (Exception ex)
                {
                    LogService.Log($"[城堡系统] 加载配置文件异常: {file}");
                    LogService.Log(ex.Message);
                }
            }

            // 从现有数据库同步城堡所有者
            SyncOwnersFromDatabase();

            LogService.Log($"[城堡系统] 初始化完成，共 {Castles.Count} 个城堡");
        }

        /// <summary>
        /// 从数据库中同步城堡所有者信息
        /// </summary>
        private static void SyncOwnersFromDatabase()
        {
            foreach (var guild in SEnvir.GuildInfoList.Binding)
            {
                if (guild.Castle == null) continue;

                // 按名称匹配城堡
                foreach (var kvp in Castles)
                {
                    if (string.Equals(kvp.Value.Name, guild.Castle.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        CastleOwners[kvp.Key] = guild.Index;
                        LogService.Log($"[城堡系统] 同步所有者: 城堡[{kvp.Value.Name}] -> 行会[{guild.GuildName}](ID={guild.Index})");
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// 每 Tick 处理（每秒由主循环调用）
        /// </summary>
        public static void Tick()
        {
            if (!_initialized) return;

            DateTime now = DateTime.UtcNow;

            // 每 10 秒检查一次攻城日程
            if (now >= _nextScheduleCheck)
            {
                _nextScheduleCheck = now.AddSeconds(10);
                CheckSchedules(now);
            }

            // 处理所有活跃的攻城战
            var activeList = ActiveSieges.Values.ToList();
            foreach (var siege in activeList)
            {
                try
                {
                    siege.Process();

                    // 清理已结束的攻城
                    if (siege.Phase == SiegePhase.Finished)
                    {
                        ActiveSieges.Remove(siege.CastleDef.CastleId);
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"[城堡系统] 攻城战处理异常: {siege.CastleDef.Name}");
                    LogService.Log(ex.Message);
                }
            }
        }

        /// <summary>
        /// 检查攻城日程，自动开始到时间的攻城
        /// </summary>
        private static void CheckSchedules(DateTime now)
        {
            foreach (var kvp in Castles)
            {
                CastleDefinition castle = kvp.Value;

                // 已有进行中的攻城，跳过
                if (ActiveSieges.ContainsKey(castle.CastleId)) continue;

                foreach (var schedule in castle.Schedules)
                {
                    // 检查星期几和时分是否匹配
                    if (now.DayOfWeek != schedule.DayOfWeek) continue;
                    if (now.Hour != schedule.Hour || now.Minute != schedule.Minute) continue;
                    if (now.Second > 5) continue; // 只在每分钟的前5秒触发

                    // 检查是否有行会宣战
                    int attackerId = GetDeclaredAttacker(castle.CastleId);
                    if (attackerId == 0) continue;

                    // 获取防守方
                    int defenderId = CastleOwners.GetValueOrDefault(castle.CastleId);

                    // 开始攻城
                    StartSiege(castle.CastleId, attackerId, defenderId);
                    break;
                }
            }
        }

        /// <summary>
        /// 获取宣战的行会
        /// </summary>
        private static int GetDeclaredAttacker(int castleId)
        {
            // TODO: 从数据库/宣战列表中查询宣战行会
            // 当前简化实现：返回第一个参与行会或0
            return 0;
        }

        /// <summary>
        /// 行会宣战 — 注册攻城意图
        /// </summary>
        public static bool DeclareWar(int castleId, int guildId)
        {
            if (!Castles.ContainsKey(castleId)) return false;

            // 检查行会是否存在
            var guild = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == guildId);
            if (guild == null) return false;

            // 不允许对已攻城行会宣战
            if (ActiveSieges.ContainsKey(castleId)) return false;

            // TODO: 将宣战记录写入数据库
            LogService.Log($"[城堡系统] 行会[{guild.GuildName}] 对 [{Castles[castleId].Name}] 宣战");

            return true;
        }

        /// <summary>
        /// 开始攻城
        /// </summary>
        public static void StartSiege(int castleId, int attackerGuildId, int defenderGuildId)
        {
            if (!Castles.TryGetValue(castleId, out var castleDef)) return;
            if (ActiveSieges.ContainsKey(castleId)) return;

            // 初始化城门血量
            foreach (var gate in castleDef.Gates)
                gate.CurrentHP = gate.MaxHP;

            var siege = new CastleSiege
            {
                CastleDef = castleDef,
                Phase = SiegePhase.Declared,
                PhaseStartTime = DateTime.UtcNow,
                SiegeStartTime = DateTime.UtcNow,
                AttackingGuildId = attackerGuildId,
                DefendingGuildId = defenderGuildId,
                ParticipantGuildIds = new HashSet<int>(),
                StatueProgress = 0,
            };

            ActiveSieges[castleId] = siege;

            // 全服广播
            string attackerName = GetGuildName(attackerGuildId) ?? "未知行会";
            string defenderName = GetGuildName(defenderGuildId) ?? "无";

            string msg = defenderGuildId > 0
                ? $"【{castleDef.Name}】攻城战开始！{attackerName} 向 {defenderName} 发起进攻！"
                : $"【{castleDef.Name}】攻城战开始！{attackerName} 发起进攻！";

            Broadcast(msg, MessageType.System);
            LogService.Log(msg);
        }

        /// <summary>
        /// 结算攻城战
        /// </summary>
        public static void SettleSiege(CastleSiege siege, int winningGuildId)
        {
            int castleId = siege.CastleDef.CastleId;
            string castleName = siege.CastleDef.Name;

            // 更新所有者
            if (winningGuildId > 0)
            {
                CastleOwners[castleId] = winningGuildId;

                // 更新数据库中的行会城堡关联
                var winnerGuild = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == winningGuildId);
                if (winnerGuild != null)
                {
                    // 查找匹配的 CastleInfo 数据库对象
                    var castleInfo = SEnvir.CastleInfoList.Binding
                        .FirstOrDefault(ci => string.Equals(ci.Name, castleName, StringComparison.OrdinalIgnoreCase));

                    // 清空旧所有者的城堡关联
                    foreach (var guild in SEnvir.GuildInfoList.Binding)
                    {
                        if (guild.Castle != null && string.Equals(guild.Castle.Name, castleName, StringComparison.OrdinalIgnoreCase))
                        {
                            guild.Castle = null;
                        }
                    }

                    // 设置新所有者
                    if (castleInfo != null)
                    {
                        winnerGuild.Castle = castleInfo;

                        // 广播城堡所有者变更
                        SEnvir.Broadcast(new S.GuildCastleInfo
                        {
                            Index = castleInfo.Index,
                            Owner = winnerGuild.GuildName
                        });

                        // 更新所有玩家的城堡 Buff
                        foreach (var player in SEnvir.Players)
                            player.ApplyCastleBuff();
                    }

                    string winnerMsg = $"【{castleName}】被 {winnerGuild.GuildName} 成功占领！";
                    Broadcast(winnerMsg, MessageType.System);
                    LogService.Log(winnerMsg);
                }
            }
            else
            {
                string msg = $"【{castleName}】攻城战结束，无人占领。";
                Broadcast(msg, MessageType.System);
                LogService.Log(msg);
            }

            // 移除活跃攻城
            if (ActiveSieges.ContainsKey(castleId))
                ActiveSieges.Remove(castleId);
        }

        /// <summary>
        /// 强制开始攻城（GM 命令）
        /// </summary>
        public static bool ForceStartSiege(int castleId, int attackerGuildId)
        {
            if (!Castles.ContainsKey(castleId)) return false;
            if (ActiveSieges.ContainsKey(castleId)) return false;

            int defenderId = CastleOwners.GetValueOrDefault(castleId);
            StartSiege(castleId, attackerGuildId, defenderId);
            return true;
        }

        /// <summary>
        /// 强制结束攻城（GM 命令）
        /// </summary>
        public static bool ForceEndSiege(int castleId)
        {
            if (!ActiveSieges.TryGetValue(castleId, out var siege)) return false;

            siege.Phase = SiegePhase.Finished;
            SettleSiege(siege, siege.DefendingGuildId);
            return true;
        }

        /// <summary>
        /// 直接占领城堡（GM 命令）
        /// </summary>
        public static bool TakeCastle(int castleId, int guildId)
        {
            if (!Castles.ContainsKey(castleId)) return false;

            // 如果有进行中的攻城，先结束
            if (ActiveSieges.TryGetValue(castleId, out var siege))
            {
                siege.Phase = SiegePhase.Finished;
                ActiveSieges.Remove(castleId);
            }

            CastleOwners[castleId] = guildId;

            var guild = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == guildId);
            if (guild != null)
            {
                var castleInfo = SEnvir.CastleInfoList.Binding
                    .FirstOrDefault(ci => string.Equals(ci.Name, Castles[castleId].Name, StringComparison.OrdinalIgnoreCase));

                foreach (var g in SEnvir.GuildInfoList.Binding)
                {
                    if (g.Castle != null && string.Equals(g.Castle.Name, Castles[castleId].Name, StringComparison.OrdinalIgnoreCase))
                        g.Castle = null;
                }

                if (castleInfo != null)
                {
                    guild.Castle = castleInfo;
                    SEnvir.Broadcast(new S.GuildCastleInfo
                    {
                        Index = castleInfo.Index,
                        Owner = guild.GuildName
                    });

                    foreach (var player in SEnvir.Players)
                        player.ApplyCastleBuff();
                }

                string msg = $"{guild.GuildName} 直接占领了【{Castles[castleId].Name}】！";
                Broadcast(msg, MessageType.System);
                LogService.Log(msg);
            }

            return true;
        }

        /// <summary>
        /// 获取行会名称
        /// </summary>
        private static string? GetGuildName(int guildId)
        {
            if (guildId <= 0) return null;
            var guild = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == guildId);
            return guild?.GuildName;
        }

        /// <summary>
        /// 获取城堡当前所有者的行会名称
        /// </summary>
        public static string GetOwnerName(int castleId)
        {
            if (!CastleOwners.TryGetValue(castleId, out var guildId)) return "无";
            return GetGuildName(guildId) ?? "无";
        }

        /// <summary>
        /// 全服广播
        /// </summary>
        private static void Broadcast(string message, MessageType type)
        {
            foreach (var con in NetworkService.Connections)
            {
                if (con.Stage == GameStage.Game || con.Stage == GameStage.Observer)
                    con.ReceiveChat(message, type);
            }
        }
    }
}
