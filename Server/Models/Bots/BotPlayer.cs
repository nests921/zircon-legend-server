using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Library;
using Library.Network;
using Library.Network.ServerPackets;
using Library.SystemModels;
using Server.Envir;
using Zircon.Server.Models.Bots.Behaviors;
using Zircon.Server.Models.Bots.Chat;
using S = Library.Network.ServerPackets;

namespace Zircon.Server.Models.Bots
{
    /// <summary>
    /// 假人玩家 — 继承 MonsterObject 复用 AI 引擎，不走完整 PlayerObject 流程
    /// </summary>
    public sealed class BotPlayer : MonsterObject
    {
        // ======================== 静态名称池 ========================

        /// <summary>中文姓氏池</summary>
        private static readonly string[] Surnames =
        {
            "张", "李", "王", "赵", "刘", "陈", "杨", "黄", "周", "吴",
            "徐", "孙", "马", "胡", "朱", "郭", "何", "罗", "高", "林",
            "郑", "梁", "谢", "宋", "唐", "韩", "曹", "许", "邓", "冯",
            "萧", "程", "蔡", "彭", "潘", "袁", "于", "董", "余", "叶",
            "蒋", "杜", "苏", "魏", "吕", "丁", "任", "姚", "沈", "卢"
        };

        /// <summary>中文名字池（单字/双字）</summary>
        private static readonly string[] GivenNames =
        {
            "天", "飞", "云", "龙", "风", "雨", "雷", "电", "星", "月",
            "日", "明", "亮", "华", "剑", "刀", "影", "魂", "灵", "神",
            "无敌", "霸", "爷", "少爷", "狂人", "英雄", "豪杰", "大侠",
            "逍遥", "清风", "明月", "青山", "流水", "寒冰", "烈火", "雷霆",
            "追风", "踏雪", "惊鸿", "残影", "幽冥", "九天", "苍穹", "碧落",
            "红尘", "紫电", "青云", "太白", "无极", "太虚"
        };

        /// <summary>预设假人名称列表</summary>
        private static readonly List<string> BotNames = new()
        {
            "测试员小明", "萌新小张", "老玩家老王", "挂机达人", "冒险者小刘",
            "打宝高手", "PK狂魔", "商人小李", "探索者", "散人玩家",
            "江湖过客", "无名小卒", "侠客行", "浪子回头", "一剑飘雪",
            "月下独酌", "风清扬", "独孤求败", "笑傲江湖", "天龙八部"
        };

        // ======================== 实例属性 ========================

        /// <summary>此假人使用的配置档案</summary>
        public BotProfile Profile { get; private set; }

        /// <summary>职业</summary>
        public MirClass Class { get; set; }

        /// <summary>性别</summary>
        public MirGender Gender { get; set; }

        /// <summary>当前行为</summary>
        public BotBehaviorType CurrentBehavior { get; set; } = BotBehaviorType.Idle;

        /// <summary>下次行为切换时间</summary>
        public DateTime NextBehaviorSwitch { get; set; } = DateTime.MinValue;

        /// <summary>行为开始时间</summary>
        public DateTime BehaviorStartTime { get; set; } = DateTime.MinValue;

        /// <summary>上次聊天时间</summary>
        public DateTime LastChatTime { get; set; } = DateTime.MinValue;

        /// <summary>是否为假人</summary>
        public bool IsBot { get; set; } = true;

        /// <summary>构造假人</summary>
        public BotPlayer()
        {
            Stats = new Stats();
            Direction = (MirDirection)SEnvir.Random.Next(8);
        }

        // ======================== 工厂方法 ========================

        /// <summary>
        /// 根据 BotProfile 创建一个假人实例
        /// </summary>
        public static BotPlayer Create(BotProfile profile)
        {
            var bot = new BotPlayer
            {
                Profile = profile,
                Class = PickRandomClass(profile),
                Gender = SEnvir.Random.Next(2) == 0 ? MirGender.Male : MirGender.Female,
                Name = GenerateName(profile)
            };

            // 随机等级
            int level = profile.MinLevel + SEnvir.Random.Next(profile.MaxLevel - profile.MinLevel + 1);
            bot.Level = level;

            // 设置模拟属性
            SetupFakeStats(bot);

            return bot;
        }

        /// <summary>根据职业分布随机选择职业</summary>
        private static MirClass PickRandomClass(BotProfile profile)
        {
            int total = 0;
            foreach (var v in profile.ClassDistribution.Values) total += v;
            if (total <= 0) return MirClass.Warrior;

            int roll = SEnvir.Random.Next(total);
            int cumulative = 0;
            foreach (var kv in profile.ClassDistribution)
            {
                cumulative += kv.Value;
                if (roll < cumulative)
                    return kv.Key;
            }
            return MirClass.Warrior;
        }

        /// <summary>根据权重随机选择行为</summary>
        public static BotBehaviorType PickRandomBehavior(BotProfile profile)
        {
            int total = 0;
            foreach (var v in profile.BehaviorWeights.Values) total += v;
            if (total <= 0) return BotBehaviorType.Idle;

            int roll = SEnvir.Random.Next(total);
            int cumulative = 0;
            foreach (var kv in profile.BehaviorWeights)
            {
                cumulative += kv.Value;
                if (roll < cumulative)
                    return kv.Key;
            }
            return BotBehaviorType.Idle;
        }

        /// <summary>生成假人名称</summary>
        public static string GenerateName(BotProfile profile)
        {
            string prefix = profile.NamePrefix ?? "";

            // 优先从名称池选取
            if (BotNames.Count > 0 && SEnvir.Random.Next(3) > 0)
            {
                return prefix + BotNames[SEnvir.Random.Next(BotNames.Count)];
            }

            // 随机组合中文姓名
            string surname = Surnames[SEnvir.Random.Next(Surnames.Length)];
            string givenName;
            if (SEnvir.Random.Next(2) == 0)
            {
                // 单字名
                givenName = GivenNames[SEnvir.Random.Next(GivenNames.Length)];
                if (givenName.Length > 2) givenName = givenName.Substring(0, 1);
            }
            else
            {
                // 双字名
                string g1 = GivenNames[SEnvir.Random.Next(GivenNames.Length)];
                string g2 = GivenNames[SEnvir.Random.Next(GivenNames.Length)];
                givenName = (g1.Length > 1 ? g1.Substring(0, 1) : g1) +
                            (g2.Length > 1 ? g2.Substring(0, 1) : g2);
            }

            return prefix + surname + givenName;
        }

        /// <summary>设置假人的模拟属性</summary>
        private static void SetupFakeStats(BotPlayer bot)
        {
            int level = bot.Level;

            // 基础 HP 根据职业不同
            int baseHp = bot.Class switch
            {
                MirClass.Warrior => 100 + level * 45,
                MirClass.Wizard => 60 + level * 20,
                MirClass.Taoist => 70 + level * 28,
                MirClass.Assassin => 75 + level * 32,
                _ => 80 + level * 30
            };

            // 基础攻击/魔法/道术
            int baseDC = level * 2 + SEnvir.Random.Next(level / 5 + 1);
            int baseMC = level * 2 + SEnvir.Random.Next(level / 5 + 1);
            int baseSC = level * 2 + SEnvir.Random.Next(level / 5 + 1);

            // 根据职业调整
            switch (bot.Class)
            {
                case MirClass.Warrior:
                    baseDC += level;
                    baseMC = level / 2;
                    baseSC = level / 2;
                    break;
                case MirClass.Wizard:
                    baseMC += level;
                    baseDC = level / 2;
                    baseSC = level / 2;
                    break;
                case MirClass.Taoist:
                    baseSC += level;
                    baseDC = level / 2;
                    baseMC = level / 2;
                    break;
                case MirClass.Assassin:
                    baseDC += level * 3 / 2;
                    baseMC = level / 3;
                    baseSC = level / 3;
                    break;
            }

            bot.Stats.Clear();
            bot.Stats[Stat.Health] = baseHp;
            bot.Stats[Stat.Mana] = 100 + level * 5;
            bot.Stats[Stat.MinDC] = Math.Max(1, baseDC / 2);
            bot.Stats[Stat.MaxDC] = baseDC;
            bot.Stats[Stat.MinMC] = Math.Max(0, baseMC / 2);
            bot.Stats[Stat.MaxMC] = baseMC;
            bot.Stats[Stat.MinSC] = Math.Max(0, baseSC / 2);
            bot.Stats[Stat.MaxSC] = baseSC;
            bot.Stats[Stat.MinAC] = level + SEnvir.Random.Next(level / 2);
            bot.Stats[Stat.MaxAC] = level * 2 + SEnvir.Random.Next(level / 2);
            bot.Stats[Stat.MinMR] = level / 2 + SEnvir.Random.Next(level / 4);
            bot.Stats[Stat.MaxMR] = level + SEnvir.Random.Next(level / 4);
            bot.Stats[Stat.Accuracy] = 10 + level;
            bot.Stats[Stat.Agility] = 5 + level / 2;
            bot.Stats[Stat.CriticalChance] = 3;

            bot.CurrentHP = bot.Stats[Stat.Health];
            bot.DisplayHP = bot.CurrentHP;
            bot.CurrentMP = bot.Stats[Stat.Mana];

            // 移动/攻击延迟 — 模仿玩家速度
            bot.MoveDelay = Math.Max(300, 600 - level * 2);
            bot.AttackDelay = Math.Max(400, 800 - level * 3);
        }

        // ======================== 生命周期 ========================

        protected override void OnSpawned()
        {
            // 不调用 base.OnSpawned() — 跳过怪物专用初始化
            RefreshStats();
            CurrentHP = Stats[Stat.Health];
            DisplayHP = CurrentHP;

            RegenTime = SEnvir.Now.AddMilliseconds(SEnvir.Random.Next((int)RegenDelay.TotalMilliseconds));
            ActionTime = SEnvir.Now;

            // 设置初始行为
            CurrentBehavior = BotBehaviorType.Idle;
            ScheduleNextBehaviorSwitch();

            AddAllObjects();
            Activate();
        }

        public override void Activate()
        {
            if (Activated) return;
            Activated = true;
            SEnvir.ActiveObjects.Add(this);
        }

        public override void DeActivate()
        {
            if (!Activated) return;
            if (NearByPlayers.Count > 0 || ActionList.Count > 0) return;
            Activated = false;
            SEnvir.ActiveObjects.Remove(this);
        }

        // ======================== 行为管理 ========================

        /// <summary>安排下次行为切换时间</summary>
        private void ScheduleNextBehaviorSwitch()
        {
            int delaySec = Profile.MinBehaviorSwitchSeconds +
                           SEnvir.Random.Next(Profile.MaxBehaviorSwitchSeconds - Profile.MinBehaviorSwitchSeconds + 1);
            NextBehaviorSwitch = SEnvir.Now.AddSeconds(delaySec);
        }

        /// <summary>根据权重选择新行为</summary>
        private void SwitchBehavior()
        {
            CurrentBehavior = PickRandomBehavior(Profile);
            BehaviorStartTime = SEnvir.Now;
            ScheduleNextBehaviorSwitch();
        }

        // ======================== Process 重写 ========================

        public override void Process()
        {
            base.Process(); // 处理 ActionList、Buff、Poison

            if (Dead)
            {
                if (SEnvir.Now > DeadTime)
                {
                    Despawn();
                    return;
                }
                return;
            }

            // 没有附近玩家时减少处理量
            if (NearByPlayers.Count == 0 && SeenByPlayers.Count == 0)
                return;

            // 行为切换
            if (SEnvir.Now >= NextBehaviorSwitch)
            {
                SwitchBehavior();
            }

            // 执行当前行为
            ExecuteCurrentBehavior();

            // 定时聊天
            TryChat();
        }

        /// <summary>执行当前行为</summary>
        private void ExecuteCurrentBehavior()
        {
            switch (CurrentBehavior)
            {
                case BotBehaviorType.Grind:
                    BehaviorGrind.Execute(this);
                    break;
                case BotBehaviorType.Idle:
                    BehaviorIdle.Execute(this);
                    break;
                case BotBehaviorType.PK:
                    BehaviorPK.Execute(this);
                    break;
                case BotBehaviorType.Explore:
                case BotBehaviorType.Farm:
                    BehaviorExplore.Execute(this);
                    break;
                case BotBehaviorType.Trade:
                    BehaviorIdle.Execute(this);
                    break;
            }
        }

        /// <summary>尝试发送聊天消息</summary>
        private void TryChat()
        {
            int chatIntervalSec = 3600 / Math.Max(1, Profile.ChatMessagesPerHour);
            if (SEnvir.Now < LastChatTime.AddSeconds(chatIntervalSec)) return;

            LastChatTime = SEnvir.Now;

            string category = CurrentBehavior switch
            {
                BotBehaviorType.PK => "战斗中",
                BotBehaviorType.Grind => "战斗中",
                BotBehaviorType.Idle => "安全区",
                _ => "通用"
            };

            string message = ChatService.GetRandomMessage(category, this);
            if (message == null) return;

            // 发送聊天到附近玩家
            string text = $"{Name}: {message}";
            foreach (var player in SeenByPlayers)
            {
                if (Functions.InRange(CurrentLocation, player.CurrentLocation, Config.MaxViewRange))
                {
                    player.Connection.ReceiveChat(text, MessageType.Normal, ObjectID);
                }
            }
        }

        /// <summary>寻找附近的合适怪物（等级差 ±5，距离 ≤ 15 格）</summary>
        public MonsterObject FindNearbyMonster(int maxDistance = 15, int levelTolerance = 5)
        {
            if (CurrentMap == null) return null;

            MonsterObject bestTarget = null;
            int bestDistance = int.MaxValue;

            foreach (var obj in CurrentMap.Objects)
            {
                if (obj.Race != ObjectType.Monster) continue;
                var mob = obj as MonsterObject;
                if (mob == null || mob == this || mob.Dead || mob.MonsterInfo == null) continue;
                if (mob.PetOwner != null) continue; // 跳过宠物

                int levelDiff = Math.Abs(mob.Level - Level);
                if (levelDiff > levelTolerance) continue;

                int dist = Functions.Distance(CurrentLocation, mob.CurrentLocation);
                if (dist > maxDistance || dist >= bestDistance) continue;

                bestDistance = dist;
                bestTarget = mob;
            }

            return bestTarget;
        }

        /// <summary>寻找附近的另一个假人进行模拟PK</summary>
        public BotPlayer FindNearbyBotForPk(int maxDistance = 15)
        {
            if (CurrentMap == null) return null;

            BotPlayer bestTarget = null;
            int bestDistance = int.MaxValue;

            foreach (var bot in BotManager.ActiveBots)
            {
                if (bot == this || bot.Dead || bot.CurrentMap != CurrentMap) continue;

                int dist = Functions.Distance(CurrentLocation, bot.CurrentLocation);
                if (dist > maxDistance || dist >= bestDistance) continue;

                bestDistance = dist;
                bestTarget = bot;
            }

            return bestTarget;
        }

        /// <summary>假人向目标攻击（模拟玩家攻击动画）</summary>
        public void BotAttack(MapObject target)
        {
            if (target == null || target.Node == null || target.Dead) return;

            Direction = Functions.DirectionFromPoint(CurrentLocation, target.CurrentLocation);
            Broadcast(new S.ObjectAttack { ObjectID = ObjectID, Direction = Direction, Location = CurrentLocation });

            UpdateAttackTime();

            // 计算伤害（简化版）
            int power = GetDC();
            int damage = Math.Max(1, power - target.GetAC());
            if (damage > 0)
            {
                target.Attacked(this, damage, Element.None);
            }
        }

        /// <summary>向随机方向走动</summary>
        public void RandomWalk()
        {
            MirDirection dir = (MirDirection)SEnvir.Random.Next(8);
            int rotation = SEnvir.Random.Next(2) == 0 ? 1 : -1;
            for (int d = 0; d < 8; d++)
            {
                if (Walk(dir)) return;
                dir = Functions.ShiftDirection(dir, rotation);
            }
            Turn((MirDirection)SEnvir.Random.Next(8));
        }

        /// <summary>
        /// 公开的 MoveTo 封装 — 行为模块通过此方法控制假人移动
        /// (基类 MoveTo 为 protected)
        /// </summary>
        public new void MoveTo(Point target)
        {
            base.MoveTo(target);
        }

        // ======================== 重写怪物方法 ========================

        public override void ProcessAI()
        {
            // 假人不使用怪物的 AI 逻辑
        }

        public override void ProcessSearch() { }
        public override void ProcessRoam() { }
        public override void ProcessTarget() { }

        public override Packet GetInfoPacket(PlayerObject ob)
        {
            // 假人以玩家形态呈现
            return new S.ObjectPlayer
            {
                ObjectID = ObjectID,
                Name = Name,
                NameColour = NameColour,
                Location = CurrentLocation,
                Direction = Direction,
                Dead = Dead,
                Class = Class,
                Gender = Gender,
                Poison = Poison,
                Buffs = Buffs.Where(x => x.Visible).Select(x => x.Type).ToList(),
                HairType = 0,
                HairColour = Color.Black,
                Weapon = 0,
                Shield = 0,
                Armour = 0,
                ArmourColour = Color.White,
                ArmourImage = 1,
                Light = 0,
                Horse = HorseType.None,
                Helmet = 0,
                HorseShape = 0,
                GuildName = ""
            };
        }

        public override Packet GetDataPacket(PlayerObject ob)
        {
            return new S.DataObjectPlayer
            {
                ObjectID = ObjectID,
                Name = Name,
                MapIndex = CurrentMap?.Info.Index ?? 0,
                CurrentLocation = CurrentLocation,
                Health = DisplayHP,
                Dead = Dead,
                MaxHealth = Stats[Stat.Health],
                MaxMana = Stats[Stat.Mana],
                Mana = CurrentMP
            };
        }

        public override int Attacked(MapObject attacker, int power, Element element, bool canReflect = true, bool ignoreShield = false, bool canCrit = true, bool canStruck = true)
        {
            if (attacker == null || attacker.Node == null || power == 0 || Dead || attacker.CurrentMap != CurrentMap) return 0;

            if (StruckTime != DateTime.MaxValue && SEnvir.Now > StruckTime.AddMilliseconds(300))
            {
                StruckTime = SEnvir.Now;
                Broadcast(new S.ObjectStruck { ObjectID = ObjectID, Direction = Direction, Location = CurrentLocation, AttackerID = attacker.ObjectID, Element = element });
            }

            ChangeHP(-power);
            return power;
        }

        public override void Die()
        {
            base.Die();
            // 假人死后不产生掉落
            Drops = null;
            DeadTime = SEnvir.Now.AddSeconds(30); // 30秒后消失
        }

        public override void OnSafeDespawn()
        {
            base.OnSafeDespawn();
            BotManager.ActiveBots.Remove(this);
        }

        public override void OnDespawned()
        {
            base.OnDespawned();
            BotManager.ActiveBots.Remove(this);
        }

        public override void CleanUp()
        {
            base.CleanUp();
            Profile = null;
        }
    }
}
