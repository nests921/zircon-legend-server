namespace Server.Data.Behavior
{
    public sealed class MonsterBehaviorData
    {
        public string MonsterName { get; init; } = "";
        public string AIType { get; init; } = "Aggressive";
        public int AttackRange { get; init; } = 1;
        public int ViewRange { get; init; } = 7;
        public int MoveSpeed { get; init; } = 1000;
        public int AttackSpeed { get; init; } = 2000;
        public List<int> SkillIds { get; init; } = new();
        public List<SkillCondition> SkillConditions { get; init; } = new();
        public int FleeHpPercent { get; init; } = 0;
        public int CallAllyRange { get; init; } = 0;
        public int OnDeathSkillId { get; init; } = 0;
        public List<string> SpawnOnDeath { get; init; } = new();
        public string? LuaScript { get; init; }
        public bool CanTame { get; init; }
        public bool IsUndead { get; init; }
    }

    public sealed class SkillCondition
    {
        public int SkillId { get; init; }
        public string Condition { get; init; } = "Always";
        public int ConditionValue { get; init; }
    }
}
