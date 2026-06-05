using System.Collections.Generic;
using Library;

namespace Zircon.Server.Models.Bots
{
    /// <summary>
    /// 假人行为类型枚举
    /// </summary>
    public enum BotBehaviorType
    {
        Grind,  // 打怪练级
        Farm,   // 刷装备材料
        PK,     // 模拟PK
        Idle,   // 挂机发呆
        Trade,  // 模拟交易
        Explore // 探索地图
    }

    /// <summary>
    /// 假人配置档案 — 定义一组假人的生成和行为参数
    /// </summary>
    public sealed class BotProfile
    {
        /// <summary>档案名称</summary>
        public string Name { get; init; } = "默认假人";

        /// <summary>职业分布（百分比）</summary>
        public Dictionary<MirClass, int> ClassDistribution { get; init; } = new()
        {
            { MirClass.Warrior, 35 },
            { MirClass.Wizard, 30 },
            { MirClass.Taoist, 25 },
            { MirClass.Assassin, 10 }
        };

        /// <summary>最小等级</summary>
        public int MinLevel { get; init; } = 20;

        /// <summary>最大等级</summary>
        public int MaxLevel { get; init; } = 60;

        /// <summary>可活动的地图名称列表</summary>
        public List<string> ActiveMaps { get; init; } = new() { "比奇城", "银杏谷" };

        /// <summary>行为权重分布（百分比）</summary>
        public Dictionary<BotBehaviorType, int> BehaviorWeights { get; init; } = new()
        {
            { BotBehaviorType.Grind, 40 },
            { BotBehaviorType.Idle, 25 },
            { BotBehaviorType.Explore, 15 },
            { BotBehaviorType.Farm, 10 },
            { BotBehaviorType.PK, 5 },
            { BotBehaviorType.Trade, 5 }
        };

        /// <summary>行为切换最小间隔（秒）</summary>
        public int MinBehaviorSwitchSeconds { get; init; } = 180;

        /// <summary>行为切换最大间隔（秒）</summary>
        public int MaxBehaviorSwitchSeconds { get; init; } = 900;

        /// <summary>移动速度倍率（1.0 = 标准速度）</summary>
        public float MoveSpeedScale { get; init; } = 1.0f;

        /// <summary>名称前缀</summary>
        public string NamePrefix { get; init; } = "";

        /// <summary>每小时发送聊天消息的数量</summary>
        public int ChatMessagesPerHour { get; init; } = 3;
    }
}
