using System.Collections.Generic;
using Library;

namespace Zircon.Server.Models.Heroes
{
    /// <summary>
    /// 英雄模板定义 — 从 JSON 配置加载的静态数据
    /// </summary>
    public sealed class HeroDefinition
    {
        public int HeroId { get; init; }
        public string Name { get; init; } = "";
        public MirClass Class { get; init; }
        public Dictionary<Stat, int> BaseStats { get; init; } = new();
        public Dictionary<Stat, float> StatGrowth { get; init; } = new();
        public List<int> LearnableSkillIds { get; init; } = new();
        public List<int> InitialSkillIds { get; init; } = new();
        public HeroRecruitCondition RecruitCondition { get; init; } = new();
    }

    /// <summary>
    /// 英雄招募条件
    /// </summary>
    public sealed class HeroRecruitCondition
    {
        public int RequiredLevel { get; init; } = 35;
        public int? RequiredQuestId { get; init; }
        public Dictionary<string, int> RequiredItems { get; init; } = new();
        public long GoldCost { get; init; } = 0;
    }

    /// <summary>
    /// 英雄行为模式
    /// </summary>
    public enum HeroMode
    {
        /// <summary>跟随 — 紧贴主人行动，不主动攻击</summary>
        Follow,
        /// <summary>攻击 — 优先攻击主人目标，否则自动找怪</summary>
        Attack,
        /// <summary>防御 — 只攻击正在攻击主人的怪物</summary>
        Defend,
        /// <summary>全自动 — 自主练级、吃药、回主人身边</summary>
        Auto
    }
}
