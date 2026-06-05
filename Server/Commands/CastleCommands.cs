using Library;
using Library.Network;
using Server.DBModels;
using Server.Envir;
using Zircon.Server.Models;
using Zircon.Server.Models.Castles;

namespace Server.Commands
{
    /// <summary>
    /// 城堡攻城系统 GM 命令
    /// </summary>
    public static class CastleCommands
    {
        /// <summary>
        /// @CASTLE — 查看城堡状态
        /// 用法: @CASTLE [城堡名]
        /// </summary>
        [Command("CASTLE",
            Description = "查看城堡状态（城主/下次攻城/攻城进度）",
            Usage = "@CASTLE [城堡名]",
            RequireGM = false,
            MinLevel = AdminLevel.Observer)]
        public static void CastleStatus(PlayerObject player, string[] args)
        {
            if (args.Length == 0)
            {
                // 列出所有城堡
                player.Connection.ReceiveChat("====== 城堡列表 ======", MessageType.System);
                foreach (var kvp in CastleSiegeManager.Castles)
                {
                    var castle = kvp.Value;
                    string owner = CastleSiegeManager.GetOwnerName(kvp.Key);
                    string status = "空闲";

                    if (CastleSiegeManager.ActiveSieges.TryGetValue(kvp.Key, out var siege))
                    {
                        status = $"攻城进行中 [{siege.Phase}] 进度: {siege.StatueProgress}";
                    }

                    player.Connection.ReceiveChat(
                        $"[{castle.CastleId}] {castle.Name} | 城主: {owner} | 状态: {status}",
                        MessageType.System);
                }
                return;
            }

            // 查询指定城堡
            string castleName = string.Join(" ", args);
            var target = CastleSiegeManager.Castles.Values
                .FirstOrDefault(c => string.Equals(c.Name, castleName, StringComparison.OrdinalIgnoreCase));

            if (target == null)
            {
                player.Connection.ReceiveChat($"找不到城堡: {castleName}", MessageType.System);
                return;
            }

            string ownerName = CastleSiegeManager.GetOwnerName(target.CastleId);
            player.Connection.ReceiveChat($"===== {target.Name} =====", MessageType.System);
            player.Connection.ReceiveChat($"城堡ID: {target.CastleId}", MessageType.System);
            player.Connection.ReceiveChat($"地图: {target.MapFileName}", MessageType.System);
            player.Connection.ReceiveChat($"城主: {ownerName}", MessageType.System);
            player.Connection.ReceiveChat($"城门数量: {target.Gates.Count}", MessageType.System);
            player.Connection.ReceiveChat($"雕像位置: ({target.PalaceStatueLocation.X}, {target.PalaceStatueLocation.Y})", MessageType.System);
            player.Connection.ReceiveChat($"税收地图数: {target.TaxableMapIndices.Count}", MessageType.System);
            player.Connection.ReceiveChat($"税率: {target.GuildTaxPercent}%", MessageType.System);

            if (target.Schedules.Count > 0)
            {
                var sched = target.Schedules[0];
                player.Connection.ReceiveChat($"下次攻城: {sched.DayOfWeek} {sched.Hour:D2}:{sched.Minute:D2}", MessageType.System);
            }

            if (CastleSiegeManager.ActiveSieges.TryGetValue(target.CastleId, out var active))
            {
                player.Connection.ReceiveChat($"当前阶段: {active.Phase}", MessageType.System);
                player.Connection.ReceiveChat($"雕像进度: {active.StatueProgress}/120", MessageType.System);

                string attacker = GetGuildName(active.AttackingGuildId) ?? "未知";
                string defender = GetGuildName(active.DefendingGuildId) ?? "未知";
                player.Connection.ReceiveChat($"进攻方: {attacker}", MessageType.System);
                player.Connection.ReceiveChat($"防守方: {defender}", MessageType.System);
            }
        }

        /// <summary>
        /// @FORCESIEGE — 强制开始攻城
        /// 用法: @FORCESIEGE 城堡ID [行会名]
        /// </summary>
        [Command("FORCESIEGE",
            Description = "强制开始攻城",
            Usage = "@FORCESIEGE 城堡ID [行会名]",
            RequireGM = true,
            MinLevel = AdminLevel.Admin)]
        public static void ForceSiege(PlayerObject player, string[] args)
        {
            if (args.Length < 1)
            {
                player.Connection.ReceiveChat("用法: @FORCESIEGE 城堡ID [行会名]", MessageType.System);
                return;
            }

            if (!int.TryParse(args[0], out int castleId))
            {
                player.Connection.ReceiveChat("城堡ID必须是数字", MessageType.System);
                return;
            }

            if (!CastleSiegeManager.Castles.ContainsKey(castleId))
            {
                player.Connection.ReceiveChat($"找不到城堡ID: {castleId}", MessageType.System);
                return;
            }

            if (CastleSiegeManager.ActiveSieges.ContainsKey(castleId))
            {
                player.Connection.ReceiveChat("该城堡已在攻城战中", MessageType.System);
                return;
            }

            int attackerGuildId = 0;

            if (args.Length >= 2)
            {
                string guildName = string.Join(" ", args.Skip(1));
                var guild = SEnvir.GuildInfoList.Binding
                    .FirstOrDefault(g => string.Equals(g.GuildName, guildName, StringComparison.OrdinalIgnoreCase));

                if (guild == null)
                {
                    player.Connection.ReceiveChat($"找不到行会: {guildName}", MessageType.System);
                    return;
                }

                attackerGuildId = guild.Index;
            }
            else if (player.Character.Account.GuildMember != null)
            {
                attackerGuildId = player.Character.Account.GuildMember.Guild.Index;
            }
            else
            {
                player.Connection.ReceiveChat("请指定进攻行会名称", MessageType.System);
                return;
            }

            if (CastleSiegeManager.ForceStartSiege(castleId, attackerGuildId))
            {
                string castleName = CastleSiegeManager.Castles[castleId].Name;
                player.Connection.ReceiveChat($"已强制开始【{castleName}】的攻城战！", MessageType.System);
            }
        }

        /// <summary>
        /// @ENDSIEGE — 强制结束攻城
        /// 用法: @ENDSIEGE 城堡ID
        /// </summary>
        [Command("ENDSIEGE",
            Description = "强制结束攻城",
            Usage = "@ENDSIEGE 城堡ID",
            RequireGM = true,
            MinLevel = AdminLevel.Admin)]
        public static void EndSiege(PlayerObject player, string[] args)
        {
            if (args.Length < 1)
            {
                player.Connection.ReceiveChat("用法: @ENDSIEGE 城堡ID", MessageType.System);
                return;
            }

            if (!int.TryParse(args[0], out int castleId))
            {
                player.Connection.ReceiveChat("城堡ID必须是数字", MessageType.System);
                return;
            }

            if (CastleSiegeManager.ForceEndSiege(castleId))
            {
                string castleName = CastleSiegeManager.Castles[castleId].Name;
                player.Connection.ReceiveChat($"已强制结束【{castleName}】的攻城战！", MessageType.System);
            }
            else
            {
                player.Connection.ReceiveChat("该城堡没有进行中的攻城战", MessageType.System);
            }
        }

        /// <summary>
        /// @TAKECASTLE — 直接占领城堡
        /// 用法: @TAKECASTLE 城堡ID [行会名]
        /// </summary>
        [Command("TAKECASTLE",
            Description = "直接占领城堡",
            Usage = "@TAKECASTLE 城堡ID [行会名]",
            RequireGM = true,
            MinLevel = AdminLevel.Admin)]
        public static void TakeCastle(PlayerObject player, string[] args)
        {
            if (args.Length < 1)
            {
                player.Connection.ReceiveChat("用法: @TAKECASTLE 城堡ID [行会名]", MessageType.System);
                return;
            }

            if (!int.TryParse(args[0], out int castleId))
            {
                player.Connection.ReceiveChat("城堡ID必须是数字", MessageType.System);
                return;
            }

            if (!CastleSiegeManager.Castles.ContainsKey(castleId))
            {
                player.Connection.ReceiveChat($"找不到城堡ID: {castleId}", MessageType.System);
                return;
            }

            int guildId = 0;

            if (args.Length >= 2)
            {
                string guildName = string.Join(" ", args.Skip(1));
                var guild = SEnvir.GuildInfoList.Binding
                    .FirstOrDefault(g => string.Equals(g.GuildName, guildName, StringComparison.OrdinalIgnoreCase));

                if (guild == null)
                {
                    player.Connection.ReceiveChat($"找不到行会: {guildName}", MessageType.System);
                    return;
                }

                guildId = guild.Index;
            }
            else if (player.Character.Account.GuildMember != null)
            {
                guildId = player.Character.Account.GuildMember.Guild.Index;
            }
            else
            {
                player.Connection.ReceiveChat("请指定行会名称", MessageType.System);
                return;
            }

            if (CastleSiegeManager.TakeCastle(castleId, guildId))
            {
                string castleName = CastleSiegeManager.Castles[castleId].Name;
                string guildName = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == guildId)?.GuildName ?? "未知";
                player.Connection.ReceiveChat($"行会 [{guildName}] 已直接占领【{castleName}】！", MessageType.System);
            }
        }

        /// <summary>
        /// 获取所有者名称（兼容 CastleSiegeManager 的内部方法签名）
        /// </summary>
        private static string? GetGuildName(int guildId)
        {
            if (guildId <= 0) return null;
            var guild = SEnvir.GuildInfoList.Binding.FirstOrDefault(g => g.Index == guildId);
            return guild?.GuildName;
        }
    }
}
