using Library;
using Server.Commands;
using Server.Envir;
using Zircon.Server.Models;
using Zircon.Server.Models.Factions;

namespace Server.Commands
{
    /// <summary>
    /// 阵营系统 GM 命令
    /// 在 PlayerChat.cs 中路由: case "FACTION" / "阵营"
    /// </summary>
    public static class FactionCommands
    {
        /// <summary>查看阵营信息 — @FACTION 或 @阵营</summary>
        public static void Info(PlayerObject player)
        {
            if (player.Character == null) return;

            if (!FactionManager.PlayerData.TryGetValue(player.Character.Index, out var data))
            {
                player.Connection.ReceiveChat("你当前没有加入任何阵营。", MessageType.System);

                // 列出所有可用阵营
                if (FactionManager.Factions.Count > 0)
                {
                    player.Connection.ReceiveChat("=== 可用阵营列表 ===", MessageType.System);
                    foreach (var def in FactionManager.Factions.Values)
                    {
                        string colorName = def.ColorArgb > 0
                            ? $"#{def.ColorArgb:X6}"
                            : "默认";
                        player.Connection.ReceiveChat(
                            $"  [{def.FactionId}] {def.Name} — 需要等级: {def.MinLevel} [颜色: {colorName}]",
                            MessageType.System);
                        if (!string.IsNullOrEmpty(def.Description))
                            player.Connection.ReceiveChat($"     {def.Description}", MessageType.System);
                    }
                }
                return;
            }

            if (!FactionManager.Factions.TryGetValue(data.FactionId, out var faction))
            {
                player.Connection.ReceiveChat("阵营数据异常。", MessageType.System);
                return;
            }

            string rankTitle = data.RankIndex >= 0 && data.RankIndex < faction.Ranks.Count
                ? faction.Ranks[data.RankIndex].Title
                : "无";

            player.Connection.ReceiveChat($"=== 阵营信息 ===", MessageType.System);
            player.Connection.ReceiveChat($"阵营: {faction.Name}", MessageType.System);
            player.Connection.ReceiveChat($"声望: {data.Reputation}", MessageType.System);
            player.Connection.ReceiveChat($"军衔: {rankTitle}", MessageType.System);

            // 军衔列表
            if (faction.Ranks.Count > 0)
            {
                player.Connection.ReceiveChat("--- 军衔列表 ---", MessageType.System);
                for (int i = 0; i < faction.Ranks.Count; i++)
                {
                    var rank = faction.Ranks[i];
                    string current = i == data.RankIndex ? " <-- 当前" : "";
                    player.Connection.ReceiveChat(
                        $"  [{rank.Title}] 需 {rank.RequiredReputation} 声望{current}",
                        MessageType.System);
                }
            }

            // 阵营关系
            if (faction.Relations.Count > 0)
            {
                player.Connection.ReceiveChat("--- 阵营关系 ---", MessageType.System);
                foreach (var rel in faction.Relations)
                {
                    if (FactionManager.Factions.TryGetValue(rel.Key, out var other))
                    {
                        string relName = rel.Value switch
                        {
                            FactionRelation.Allied => "同盟",
                            FactionRelation.Neutral => "中立",
                            FactionRelation.Hostile => "敌对",
                            FactionRelation.AtWar => "战争",
                            _ => "未知"
                        };
                        player.Connection.ReceiveChat($"  {other.Name}: {relName}", MessageType.System);
                    }
                }
            }
        }

        /// <summary>加入阵营 — @FACTION_JOIN <FactionId> 或 @加入阵营 <FactionId></summary>
        public static void Join(PlayerObject player, string[] parts)
        {
            if (player.Character == null) return;

            if (parts.Length < 2)
            {
                player.Connection.ReceiveChat("用法: @FACTION_JOIN <阵营ID>", MessageType.System);
                return;
            }

            if (!int.TryParse(parts[1], out int factionId))
            {
                player.Connection.ReceiveChat("阵营ID必须是数字。", MessageType.System);
                return;
            }

            FactionManager.JoinFaction(player, factionId);
        }

        /// <summary>退出阵营 — @FACTION_LEAVE 或 @退出阵营</summary>
        public static void Leave(PlayerObject player)
        {
            FactionManager.LeaveFaction(player);
        }

        /// <summary>GM命令: 设置某玩家声望</summary>
        public static void SetReputation(PlayerObject gm, string[] parts)
        {
            if (gm.Character?.Account?.Identify < AccountIdentity.Admin)
            {
                gm.Connection.ReceiveChat("权限不足。", MessageType.System);
                return;
            }

            if (parts.Length < 3)
            {
                gm.Connection.ReceiveChat("用法: @FACTION_REP <角色名> <声望值>", MessageType.System);
                return;
            }

            var target = SEnvir.GetPlayerByCharacter(parts[1]);
            if (target?.Character == null)
            {
                gm.Connection.ReceiveChat($"找不到在线角色: {parts[1]}", MessageType.System);
                return;
            }

            if (!long.TryParse(parts[2], out long rep))
            {
                gm.Connection.ReceiveChat("声望值必须是数字。", MessageType.System);
                return;
            }

            if (!FactionManager.PlayerData.TryGetValue(target.Character.Index, out var data))
            {
                gm.Connection.ReceiveChat($"{target.Name} 没有加入任何阵营。", MessageType.System);
                return;
            }

            data.Reputation = Math.Max(0, rep);
            target.ApplyFactionBuff();

            gm.Connection.ReceiveChat($"已设置 {target.Name} 的声望为 {rep}", MessageType.System);
            target.Connection.ReceiveChat($"你的阵营声望已变更为 {rep}", MessageType.System);
        }
    }
}
