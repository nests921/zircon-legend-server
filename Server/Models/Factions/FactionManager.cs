using System.Drawing;
using System.Text.Json;
using Library;
using Server.DBModels;
using Server.Envir;
using Zircon.Server.Models;

namespace Zircon.Server.Models.Factions
{
    /// <summary>阵营管理器 — 加载、加入/退出、声望、关系</summary>
    public static class FactionManager
    {
        /// <summary>所有阵营定义 (FactionId -> Definition)</summary>
        public static readonly Dictionary<int, FactionDefinition> Factions = new();

        /// <summary>玩家阵营数据 (Character Index -> Data)</summary>
        public static readonly Dictionary<int, PlayerFactionData> PlayerData = new();

        private static bool _initialized;

        /// <summary>从 datas/factions/*.json 加载阵营配置</summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            Factions.Clear();
            PlayerData.Clear();

            string dir = Path.Combine(Directory.GetCurrentDirectory(), "datas", "factions");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                LogService.Log("[阵营系统] datas/factions 目录不存在，已创建");
                return;
            }

            foreach (string file in Directory.GetFiles(dir, "*.json"))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var def = JsonSerializer.Deserialize<FactionDefinition>(json);
                    if (def == null || def.FactionId <= 0 || string.IsNullOrEmpty(def.Name))
                    {
                        LogService.Log($"[阵营系统] 跳过无效配置: {file}");
                        continue;
                    }
                    if (Factions.ContainsKey(def.FactionId))
                    {
                        LogService.Log($"[阵营系统] 重复 FactionId={def.FactionId}，跳过: {file}");
                        continue;
                    }
                    Factions[def.FactionId] = def;
                    LogService.Log($"[阵营系统] 加载: {def.Name} (ID={def.FactionId})");
                }
                catch (Exception ex)
                {
                    LogService.Log($"[阵营系统] 加载失败: {file} — {ex.Message}");
                }
            }

            LogService.Log($"[阵营系统] 共加载 {Factions.Count} 个阵营");
        }

        /// <summary>玩家加入阵营</summary>
        public static bool JoinFaction(PlayerObject player, int factionId)
        {
            if (player.Character == null) return false;

            int charIndex = player.Character.Index;

            // 已有阵营
            if (PlayerData.ContainsKey(charIndex))
            {
                player.Connection.ReceiveChat("你已经加入了一个阵营，请先退出。", MessageType.System);
                return false;
            }

            if (!Factions.TryGetValue(factionId, out var def))
            {
                player.Connection.ReceiveChat("指定的阵营不存在。", MessageType.System);
                return false;
            }

            // 等级检查
            if (player.Level < def.MinLevel)
            {
                player.Connection.ReceiveChat($"加入 {def.Name} 需要等级 {def.MinLevel}，你当前等级 {player.Level}。", MessageType.System);
                return false;
            }

            var data = new PlayerFactionData
            {
                FactionId = factionId,
                Reputation = 0,
                RankIndex = -1,
            };
            PlayerData[charIndex] = data;

            // 应用阵营 Buff
            player.ApplyFactionBuff();

            player.Connection.ReceiveChat($"你已加入阵营【{def.Name}】！", MessageType.System);
            LogService.Log($"[阵营系统] {player.Name} 加入 {def.Name}");

            // 通知同阵营在线成员
            NotifyFactionMembers(factionId, $"[阵营] {player.Name} 加入了阵营！");

            return true;
        }

        /// <summary>玩家退出阵营</summary>
        public static bool LeaveFaction(PlayerObject player)
        {
            if (player.Character == null) return false;

            int charIndex = player.Character.Index;

            if (!PlayerData.TryGetValue(charIndex, out var data)) return false;

            if (!Factions.TryGetValue(data.FactionId, out var def))
            {
                PlayerData.Remove(charIndex);
                player.ApplyFactionBuff();
                return true;
            }

            // 声望减半惩罚
            long lostRep = data.Reputation / 2;
            data.Reputation = 0;

            int prevFactionId = data.FactionId;
            PlayerData.Remove(charIndex);
            player.ApplyFactionBuff();

            player.Connection.ReceiveChat($"你已退出阵营【{def.Name}】，损失了 {lostRep} 点声望。", MessageType.System);
            LogService.Log($"[阵营系统] {player.Name} 退出 {def.Name}，损失 {lostRep} 声望");

            NotifyFactionMembers(prevFactionId, $"[阵营] {player.Name} 退出了阵营。");

            return true;
        }

        /// <summary>PvP 击杀处理 — 更新声望</summary>
        public static void OnPvPKill(PlayerObject killer, PlayerObject victim)
        {
            if (killer.Character == null || victim.Character == null) return;

            if (!PlayerData.TryGetValue(killer.Character.Index, out var killerData)) return;
            if (!PlayerData.TryGetValue(victim.Character.Index, out var victimData)) return;

            // 同阵营击杀扣声望
            if (killerData.FactionId == victimData.FactionId)
            {
                long penalty = 500;
                killerData.Reputation = Math.Max(0, killerData.Reputation - penalty);
                killer.Connection.ReceiveChat($"你杀害了同阵营成员，声望减少 {penalty}。", MessageType.System);
                CheckRankChange(killer, killerData);
                return;
            }

            // 根据阵营关系决定声望变化
            var relation = GetRelation(killerData.FactionId, victimData.FactionId);
            switch (relation)
            {
                case FactionRelation.Hostile:
                case FactionRelation.AtWar:
                    long gain = 100;
                    killerData.Reputation += gain;
                    killer.Connection.ReceiveChat($"击杀敌对阵营成员，声望 +{gain}。", MessageType.System);

                    long loss = 50;
                    victimData.Reputation = Math.Max(0, victimData.Reputation - loss);
                    CheckRankChange(killer, killerData);
                    CheckRankChange(victim, victimData);
                    break;

                case FactionRelation.Neutral:
                    // 中立击杀少量扣声望
                    long neutralPenalty = 20;
                    killerData.Reputation = Math.Max(0, killerData.Reputation - neutralPenalty);
                    killer.Connection.ReceiveChat($"击杀中立阵营成员，声望减少 {neutralPenalty}。", MessageType.System);
                    CheckRankChange(killer, killerData);
                    break;

                // Allied = 同阵营已在上面处理
            }
        }

        /// <summary>获取两个阵营之间的关系（对称）</summary>
        public static FactionRelation GetRelation(int factionA, int factionB)
        {
            if (factionA == factionB) return FactionRelation.Allied;

            if (Factions.TryGetValue(factionA, out var defA) && defA.Relations.TryGetValue(factionB, out var relation))
                return relation;

            if (Factions.TryGetValue(factionB, out var defB) && defB.Relations.TryGetValue(factionA, out var relation2))
                return relation2;

            return FactionRelation.Neutral;
        }

        /// <summary>检查并更新玩家军衔</summary>
        private static void CheckRankChange(PlayerObject player, PlayerFactionData data)
        {
            if (!Factions.TryGetValue(data.FactionId, out var def)) return;

            int newRank = -1;
            for (int i = def.Ranks.Count - 1; i >= 0; i--)
            {
                if (data.Reputation >= def.Ranks[i].RequiredReputation)
                {
                    newRank = i;
                    break;
                }
            }

            if (newRank != data.RankIndex)
            {
                data.RankIndex = newRank;
                player.ApplyFactionBuff();

                string title = newRank >= 0 ? def.Ranks[newRank].Title : "无";
                player.Connection.ReceiveChat($"你的军衔已变更为: {title}", MessageType.System);
            }
        }

        /// <summary>通知同阵营在线玩家</summary>
        public static void NotifyFactionMembers(int factionId, string message)
        {
            foreach (var player in SEnvir.Players)
            {
                if (player.Character == null) continue;
                if (!PlayerData.TryGetValue(player.Character.Index, out var pd)) continue;
                if (pd.FactionId != factionId) continue;

                player.Connection.ReceiveChat(message, MessageType.System);
            }
        }

        /// <summary>获取玩家在当前军衔下的属性加成</summary>
        public static Dictionary<Stat, int> GetRankStatBonus(PlayerFactionData data)
        {
            if (data.RankIndex < 0) return new Dictionary<Stat, int>();

            if (!Factions.TryGetValue(data.FactionId, out var def)) return new Dictionary<Stat, int>();
            if (data.RankIndex >= def.Ranks.Count) return new Dictionary<Stat, int>();

            return def.Ranks[data.RankIndex].StatBonus;
        }
    }
}
