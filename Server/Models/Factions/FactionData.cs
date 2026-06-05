using Library;

namespace Zircon.Server.Models.Factions
{
    /// <summary>阵营间关系</summary>
    public enum FactionRelation
    {
        Allied = 0,     // 同盟 — 不可攻击
        Neutral = 1,    // 中立 — 默认关系
        Hostile = 2,    // 敌对 — PvP 可获得声望
        AtWar = 3,      // 战争 — 自动敌对，阵营战期间
    }

    /// <summary>阵营成员运行时数据</summary>
    public sealed class PlayerFactionData
    {
        public int FactionId { get; set; }
        public long Reputation { get; set; }
        public int RankIndex { get; set; } = -1; // -1 表示未达到任何军衔
    }

    /// <summary>阵营定义（从 JSON 加载）</summary>
    public sealed class FactionDefinition
    {
        public int FactionId { get; init; }
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";

        // Color 用 ARGB 整数序列化，JSON 中写 "Color": 16777215
        public int ColorArgb { get; init; } = -1;

        public int MinLevel { get; init; } = 30;

        /// <summary>加入阵营时获得的常驻 Buff</summary>
        public Dictionary<Stat, int> FactionBuff { get; init; } = new();

        public List<FactionRank> Ranks { get; init; } = new();

        /// <summary>Key=对方阵营ID, Value=关系</summary>
        public Dictionary<int, FactionRelation> Relations { get; init; } = new();
    }

    /// <summary>阵营军衔定义</summary>
    public sealed class FactionRank
    {
        public string Title { get; init; } = "";
        public long RequiredReputation { get; init; }
        public Dictionary<Stat, int> StatBonus { get; init; } = new();
        public bool CanDeclareWar { get; init; }
    }

    /// <summary>阵营战状态</summary>
    public enum FactionWarState
    {
        None,
        Declared,       // 宣战
        Prepare,        // 准备期 (30min)
        Active,         // 战斗中 (60min)
        Finished,       // 已结束
    }
}
