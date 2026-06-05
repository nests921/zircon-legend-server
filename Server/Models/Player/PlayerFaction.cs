using Library;
using Server.Envir;
using Zircon.Server.Models.Factions;

namespace Zircon.Server.Models
{
    public sealed partial class PlayerObject
    {
        /// <summary>应用或清除阵营 Buff，在 RefreshStats 的 Buff 循环中被加载</summary>
        public void ApplyFactionBuff()
        {
            // 清除旧阵营 Buff
            BuffRemove(BuffType.Faction);

            if (Character == null) return;

            if (!FactionManager.PlayerData.TryGetValue(Character.Index, out var data))
                return;

            if (!FactionManager.Factions.TryGetValue(data.FactionId, out var def))
                return;

            var stats = new Stats();

            // 阵营基础 Buff
            foreach (var kv in def.FactionBuff)
                stats[kv.Key] += kv.Value;

            // 军衔加成
            var rankBonus = FactionManager.GetRankStatBonus(data);
            foreach (var kv in rankBonus)
                stats[kv.Key] += kv.Value;

            if (stats.Count == 0) return;

            BuffAdd(BuffType.Faction, TimeSpan.MaxValue, stats, true, false, TimeSpan.Zero);
        }
    }
}
