using System.Drawing;
using Library;
using Library.SystemModels;
using Server.Envir;
using Server.DBModels;
using Library.Network;
using Library.Network.ServerPackets;

namespace Zircon.Server.Models.Castles
{
    /// <summary>
    /// 攻城战实例 — 状态机驱动
    /// </summary>
    public sealed class CastleSiege
    {
        public CastleDefinition CastleDef { get; set; } = null!;
        public SiegePhase Phase { get; set; } = SiegePhase.Declared;
        public DateTime PhaseStartTime { get; set; }
        public int AttackingGuildId { get; set; }
        public int DefendingGuildId { get; set; }
        public HashSet<int> ParticipantGuildIds { get; set; } = new();
        public int StatueProgress { get; set; } // -120 ~ 120, -120 = 进攻方获胜
        public DateTime SiegeStartTime { get; set; }
        public int GuildWarId { get; set; }

        // 备战阶段时长（分钟）
        private const int PrepareMinutes = 30;
        // 城门阶段超时（分钟）
        private const int GatePhaseTimeoutMinutes = 45;
        // 雕像争夺阶段超时（分钟）
        private const int StatuePhaseTimeoutMinutes = 30;
        // 攻城总超时（分钟）
        private const int TotalSiegeTimeoutMinutes = 120;

        /// <summary>
        /// 每个 Tick 的处理（每秒调用一次）
        /// </summary>
        public void Process()
        {
            if (Phase == SiegePhase.Finished) return;

            // 检查总超时
            if ((DateTime.UtcNow - SiegeStartTime).TotalMinutes >= TotalSiegeTimeoutMinutes)
            {
                Settle(winningGuildId: DefendingGuildId);
                return;
            }

            switch (Phase)
            {
                case SiegePhase.Declared:
                    ProcessDeclared();
                    break;
                case SiegePhase.GatePhase:
                    ProcessGatePhase();
                    break;
                case SiegePhase.InnerCityPhase:
                    ProcessInnerCityPhase();
                    break;
                case SiegePhase.PalaceStatue:
                    ProcessPalaceStatue();
                    break;
            }
        }

        /// <summary>
        /// 备战阶段：倒计时结束后进入城门战
        /// </summary>
        private void ProcessDeclared()
        {
            if ((DateTime.UtcNow - PhaseStartTime).TotalMinutes >= PrepareMinutes)
            {
                AdvanceTo(SiegePhase.GatePhase);
            }
        }

        /// <summary>
        /// 城门阶段：所有城门被摧毁后进入内城巷战
        /// </summary>
        private void ProcessGatePhase()
        {
            // 检查所有城门是否被摧毁
            if (CastleDef.Gates.Count > 0 && CastleDef.Gates.All(g => g.IsDestroyed))
            {
                AdvanceTo(SiegePhase.InnerCityPhase);
                return;
            }

            // 城门阶段超时，直接进入内城
            if ((DateTime.UtcNow - PhaseStartTime).TotalMinutes >= GatePhaseTimeoutMinutes)
            {
                BroadcastMessage("城门阶段超时，攻入内城！", MessageType.System);
                AdvanceTo(SiegePhase.InnerCityPhase);
            }
        }

        /// <summary>
        /// 内城巷战：进攻方抵达雕像区域后进入雕像争夺
        /// </summary>
        private void ProcessInnerCityPhase()
        {
            if (HasAttackerReachedStatue())
            {
                AdvanceTo(SiegePhase.PalaceStatue);
            }
        }

        /// <summary>
        /// 雕像争夺：拉锯战进度条
        /// </summary>
        private void ProcessPalaceStatue()
        {
            UpdateStatueProgress();

            // 进攻方占领雕像
            if (StatueProgress <= -120)
            {
                BroadcastMessage($"进攻方成功占领了【{CastleDef.Name}】的雕像！", MessageType.System);
                Settle(winningGuildId: AttackingGuildId);
                return;
            }

            // 防守方完全守住
            if (StatueProgress >= 120)
            {
                BroadcastMessage($"防守方成功守住了【{CastleDef.Name}】的雕像！", MessageType.System);
                Settle(winningGuildId: DefendingGuildId);
                return;
            }

            // 雕像阶段超时，防守方获胜
            if ((DateTime.UtcNow - PhaseStartTime).TotalMinutes >= StatuePhaseTimeoutMinutes)
            {
                BroadcastMessage("雕像争夺时间结束，防守方获胜！", MessageType.System);
                Settle(winningGuildId: DefendingGuildId);
            }
        }

        /// <summary>
        /// 检查是否有进攻方玩家接近雕像区域
        /// </summary>
        private bool HasAttackerReachedStatue()
        {
            var mapInfo = GetCastleMap();
            if (mapInfo == null) return false;

            var map = SEnvir.GetMap(mapInfo);
            if (map == null) return false;

            int detectionRadius = 12;
            Point statue = CastleDef.PalaceStatueLocation;

            foreach (var player in map.Players)
            {
                if (player.Character?.Account?.GuildMember == null) continue;
                int guildId = player.Character.Account.GuildMember.Guild.Index;

                if (guildId == AttackingGuildId || ParticipantGuildIds.Contains(guildId))
                {
                    if (Functions.InRange(player.CurrentLocation, statue, detectionRadius))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 更新雕像争夺进度
        /// </summary>
        private void UpdateStatueProgress()
        {
            var mapInfo = GetCastleMap();
            if (mapInfo == null) return;

            var map = SEnvir.GetMap(mapInfo);
            if (map == null) return;

            int radius = 10;
            Point statue = CastleDef.PalaceStatueLocation;
            int attackCount = 0, defendCount = 0;

            foreach (var player in map.Players)
            {
                if (player.Character?.Account?.GuildMember == null) continue;
                if (!Functions.InRange(player.CurrentLocation, statue, radius)) continue;

                int guildId = player.Character.Account.GuildMember.Guild.Index;

                if (guildId == AttackingGuildId || ParticipantGuildIds.Contains(guildId))
                    attackCount++;
                else if (guildId == DefendingGuildId)
                    defendCount++;
            }

            int delta = 0;

            if (attackCount > 0 && defendCount == 0)
            {
                // 进攻方独占雕像区域，快速占领
                delta = -10;
            }
            else if (attackCount > defendCount)
            {
                // 进攻方人数占优，缓慢推进
                int advantage = attackCount - defendCount;
                delta = -Math.Min(5, advantage * 2);
            }
            else if (defendCount > attackCount)
            {
                // 防守方人数占优，缓慢反推
                int advantage = defendCount - attackCount;
                delta = Math.Min(5, advantage * 2);
            }

            if (delta != 0)
            {
                int oldProgress = StatueProgress;
                StatueProgress = Math.Clamp(StatueProgress + delta, -120, 120);

                // 进度变化超过 10 点时广播通知
                if (Math.Abs(StatueProgress - oldProgress) >= 10 || delta <= -10 || delta >= 10)
                {
                    BroadcastMessage($"雕像争夺进度：{StatueProgress}/120", MessageType.Hint);
                }
            }
        }

        /// <summary>
        /// 城门受到伤害
        /// </summary>
        public bool DamageGate(int gateIndex, int damage)
        {
            if (Phase != SiegePhase.GatePhase) return false;
            if (gateIndex < 0 || gateIndex >= CastleDef.Gates.Count) return false;

            var gate = CastleDef.Gates[gateIndex];
            gate.CurrentHP = Math.Max(0, gate.CurrentHP - damage);

            if (gate.IsDestroyed)
            {
                BroadcastMessage($"城门 #{gateIndex + 1} 已被摧毁！", MessageType.System);
            }

            return gate.IsDestroyed;
        }

        /// <summary>
        /// 推进到下一阶段
        /// </summary>
        private void AdvanceTo(SiegePhase nextPhase)
        {
            Phase = nextPhase;
            PhaseStartTime = DateTime.UtcNow;

            string phaseName = nextPhase switch
            {
                SiegePhase.GatePhase => "城门攻防战",
                SiegePhase.InnerCityPhase => "内城巷战",
                SiegePhase.PalaceStatue => "雕像争夺战",
                SiegePhase.Finished => "攻城结束",
                _ => nextPhase.ToString()
            };

            BroadcastMessage($"【{CastleDef.Name}】攻城战进入阶段：{phaseName}", MessageType.System);
        }

        /// <summary>
        /// 结算攻城战
        /// </summary>
        private void Settle(int winningGuildId)
        {
            Phase = SiegePhase.Finished;
            CastleSiegeManager.SettleSiege(this, winningGuildId);
        }

        /// <summary>
        /// 获取城堡所在的地图信息
        /// </summary>
        public MapInfo? GetCastleMap()
        {
            return SEnvir.MapInfoList.Binding
                .FirstOrDefault(m => string.Equals(m.FileName, CastleDef.MapFileName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 全服广播消息
        /// </summary>
        public void BroadcastMessage(string message, MessageType type)
        {
            foreach (var con in NetworkService.Connections)
            {
                if (con.Stage == GameStage.Game || con.Stage == GameStage.Observer)
                    con.ReceiveChat(message, type);
            }
        }
    }
}
