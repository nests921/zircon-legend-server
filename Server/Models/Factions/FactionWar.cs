using Library;
using Server.Envir;

namespace Zircon.Server.Models.Factions
{
    /// <summary>阵营战</summary>
    public sealed class FactionWar
    {
        public int AttackerFactionId { get; }
        public int DefenderFactionId { get; }
        public FactionWarState State { get; private set; } = FactionWarState.Declared;
        public DateTime StateTime { get; private set; }

        /// <summary>据点列表</summary>
        public List<CapturePoint> CapturePoints { get; } = new();

        public FactionWar(int attackerId, int defenderId)
        {
            AttackerFactionId = attackerId;
            DefenderFactionId = defenderId;
            StateTime = SEnvir.Now;
        }

        /// <summary>推进状态机，由游戏主循环定期调用</summary>
        public void Tick()
        {
            var now = SEnvir.Now;

            switch (State)
            {
                case FactionWarState.Declared:
                    // 进入准备阶段
                    TransitionTo(FactionWarState.Prepare);
                    Broadcast($"[阵营战] 阵营战即将开始，30分钟后进入战斗！");
                    break;

                case FactionWarState.Prepare:
                    if ((now - StateTime).TotalMinutes >= 30)
                    {
                        TransitionTo(FactionWarState.Active);
                        Broadcast($"[阵营战] 战斗开始！");
                    }
                    break;

                case FactionWarState.Active:
                    // 更新据点占领进度
                    foreach (var cp in CapturePoints)
                        cp.Tick();

                    if ((now - StateTime).TotalMinutes >= 60)
                    {
                        TransitionTo(FactionWarState.Finished);
                        Broadcast($"[阵营战] 阵营战已结束！");
                    }
                    break;

                case FactionWarState.Finished:
                    // 保持结束状态，外部清理
                    break;
            }
        }

        private void TransitionTo(FactionWarState newState)
        {
            State = newState;
            StateTime = SEnvir.Now;
        }

        private void Broadcast(string message)
        {
            FactionManager.NotifyFactionMembers(AttackerFactionId, message);
            FactionManager.NotifyFactionMembers(DefenderFactionId, message);
        }

        /// <summary>宣战 — 由阵营领袖/管理员调用</summary>
        public static FactionWar? DeclareWar(int attackerId, int defenderId)
        {
            if (!FactionManager.Factions.ContainsKey(attackerId)) return null;
            if (!FactionManager.Factions.ContainsKey(defenderId)) return null;

            // 检查是否已有进行中的战争
            if (ActiveWars.Values.Any(w =>
                (w.AttackerFactionId == attackerId && w.DefenderFactionId == defenderId) ||
                (w.AttackerFactionId == defenderId && w.DefenderFactionId == attackerId)))
            {
                return null;
            }

            var war = new FactionWar(attackerId, defenderId);
            ActiveWars[war.WarId] = war;
            return war;
        }

        public string WarId => $"{AttackerFactionId}_{DefenderFactionId}";

        /// <summary>所有进行中的阵营战</summary>
        public static readonly Dictionary<string, FactionWar> ActiveWars = new();
    }

    /// <summary>据点 — 阵营战中的占领目标</summary>
    public sealed class CapturePoint
    {
        public string Name { get; }
        public string MapFileName { get; }
        public int LocationX { get; }
        public int LocationY { get; }
        public int Radius { get; }

        /// <summary>-100 ~ 100, 负值表示守方占领, 正值表示攻方占领</summary>
        public int Progress { get; private set; }

        /// <summary>占领方 FactionId, 0 表示无人占领</summary>
        public int OwnerFactionId { get; private set; }

        public CapturePoint(string name, string mapFile, int x, int y, int radius = 10)
        {
            Name = name;
            MapFileName = mapFile;
            LocationX = x;
            LocationY = y;
            Radius = radius;
        }

        /// <summary>每 Tick 更新占领进度（每秒调用一次）</summary>
        public void Tick()
        {
            // 统计范围内双方玩家人数
            int attackers = 0;
            int defenders = 0;

            foreach (var player in SEnvir.Players)
            {
                if (player.Character?.CurrentMap == null) continue;
                if (!string.Equals(player.Character.CurrentMap.FileName, MapFileName,
                        StringComparison.OrdinalIgnoreCase)) continue;

                int dx = Math.Abs(player.CurrentLocation.X - LocationX);
                int dy = Math.Abs(player.CurrentLocation.Y - LocationY);
                if (dx > Radius || dy > Radius) continue;

                if (!FactionManager.PlayerData.TryGetValue(player.Character.Index, out var pd)) continue;

                if (pd.FactionId == OwnerFactionId || OwnerFactionId == 0)
                    defenders++;
                else
                    attackers++;
            }

            int diff = attackers - defenders;

            // 人数差决定进度变化速度
            if (Math.Abs(diff) >= 3)
                Progress += Math.Sign(diff) * 2;
            else if (Math.Abs(diff) >= 1)
                Progress += Math.Sign(diff);

            Progress = Math.Clamp(Progress, -100, 100);

            // 占领判定
            if (Progress >= 100)
            {
                Progress = 0;
                // 找出该阵营的 war
                var war = FactionWar.ActiveWars.Values.FirstOrDefault(w =>
                    w.CapturePoints.Contains(this));
                if (war != null)
                {
                    OwnerFactionId = war.AttackerFactionId;
                    FactionManager.NotifyFactionMembers(war.AttackerFactionId,
                        $"[阵营战] 攻方占领了据点【{Name}】！");
                    FactionManager.NotifyFactionMembers(war.DefenderFactionId,
                        $"[阵营战] 据点【{Name}】被攻方占领！");
                }
            }
            else if (Progress <= -100)
            {
                Progress = 0;
                var war = FactionWar.ActiveWars.Values.FirstOrDefault(w =>
                    w.CapturePoints.Contains(this));
                if (war != null)
                {
                    OwnerFactionId = war.DefenderFactionId;
                    FactionManager.NotifyFactionMembers(war.DefenderFactionId,
                        $"[阵营战] 守方夺回了据点【{Name}】！");
                    FactionManager.NotifyFactionMembers(war.AttackerFactionId,
                        $"[阵营战] 据点【{Name}】被守方夺回！");
                }
            }
        }
    }
}
