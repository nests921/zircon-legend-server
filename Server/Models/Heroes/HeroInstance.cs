using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Library;
using Library.Network;
using Library.Network.ServerPackets;
using Library.SystemModels;
using Server.DBModels;
using Server.Envir;
using Zircon.Server.Models.Heroes.Behavior;
using S = Library.Network.ServerPackets;

namespace Zircon.Server.Models.Heroes
{
    /// <summary>
    /// 英雄实例 — 继承 MonsterObject 复用移动/攻击/AI 管道
    /// </summary>
    public sealed class HeroInstance : MonsterObject
    {
        // ======================== 属性 ========================

        /// <summary>英雄模板</summary>
        public HeroDefinition Definition { get; private set; }

        /// <summary>主人</summary>
        public PlayerObject Owner { get; private set; }

        /// <summary>英雄是否处于出战状态</summary>
        public bool IsActive { get; set; }

        /// <summary>忠诚度 0-100，影响属性发挥比例</summary>
        public int Loyalty { get; set; } = 50;

        /// <summary>当前行为模式</summary>
        public HeroMode Mode { get; set; } = HeroMode.Follow;

        /// <summary>英雄经验值</summary>
        public long HeroExperience { get; set; }

        /// <summary>英雄等级（独立于主人等级）</summary>
        public int HeroLevel { get; set; } = 1;

        /// <summary>英雄装备槽（7 个）</summary>
        public UserItem?[] Equipment { get; private set; } = new UserItem?[7];

        /// <summary>已学习的技能列表（技能 ID -> 等级）</summary>
        public Dictionary<int, int> Skills { get; private set; } = new();

        /// <summary>英雄名称（玩家自定）</summary>
        public string HeroName { get; set; }

        // ======================== 构造 ========================

        public HeroInstance(HeroDefinition definition, PlayerObject owner, string name)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            HeroName = name ?? definition.Name;

            Stats = new Stats();
            Direction = (MirDirection)SEnvir.Random.Next(8);

            // 初始化属性
            ApplyBaseStats();
        }

        // ======================== 属性计算 ========================

        /// <summary>根据模板基础属性和等级计算属性</summary>
        private void ApplyBaseStats()
        {
            Stats.Clear();

            // 基础属性
            foreach (var kv in Definition.BaseStats)
            {
                Stats[kv.Key] = kv.Value;
            }

            // 成长属性（每级增加）
            foreach (var kv in Definition.StatGrowth)
            {
                int growthValue = (int)(kv.Value * (HeroLevel - 1));
                Stats[kv.Key] += growthValue;
            }

            // 装备加成
            ApplyEquipmentStats();

            // 忠诚度修正（满忠诚 100% 发挥，最低 50%）
            float loyaltyFactor = 0.5f + (Loyalty / 100f) * 0.5f;
            Stats[Stat.MinDC] = (int)(Stats[Stat.MinDC] * loyaltyFactor);
            Stats[Stat.MaxDC] = (int)(Stats[Stat.MaxDC] * loyaltyFactor);
            Stats[Stat.MinMC] = (int)(Stats[Stat.MinMC] * loyaltyFactor);
            Stats[Stat.MaxMC] = (int)(Stats[Stat.MaxMC] * loyaltyFactor);
            Stats[Stat.MinSC] = (int)(Stats[Stat.MinSC] * loyaltyFactor);
            Stats[Stat.MaxSC] = (int)(Stats[Stat.MaxSC] * loyaltyFactor);

            // 初始化血量/魔法
            CurrentHP = Stats[Stat.Health];
            CurrentMP = Stats[Stat.Mana];
        }

        /// <summary>装备属性加成</summary>
        private void ApplyEquipmentStats()
        {
            for (int i = 0; i < Equipment.Length; i++)
            {
                var item = Equipment[i];
                if (item == null || item.Info == null) continue;

                foreach (var kv in item.Info.Stats.Values)
                {
                    Stats[kv.Key] += kv.Value;
                }
            }
        }

        /// <summary>刷新属性</summary>
        public void RefreshHeroStats()
        {
            ApplyBaseStats();
        }

        // ======================== 经验获取 ========================

        /// <summary>英雄获得经验（主人获得经验的 60%）</summary>
        public void GainHeroExperience(long amount)
        {
            if (amount <= 0) return;

            HeroExperience += amount;

            // 检查升级
            while (HeroExperience >= ExperienceForNextLevel(HeroLevel))
            {
                HeroExperience -= ExperienceForNextLevel(HeroLevel);
                HeroLevel++;
                RefreshHeroStats();
                Broadcast(new S.LevelChanged { ObjectID = ObjectID, Level = HeroLevel });
            }
        }

        /// <summary>升级所需经验（简单公式）</summary>
        private static long ExperienceForNextLevel(int level)
        {
            return 100L * level * level + 50L * level;
        }

        // ======================== MapObject 重写 ========================

        public override ObjectType Race => ObjectType.Monster;

        public override string Name
        {
            get => HeroName;
            set => HeroName = value;
        }

        public override int Level
        {
            get => HeroLevel;
            set => HeroLevel = value;
        }

        // ======================== AI 生命周期 ========================

        protected override void OnSpawned()
        {
            RefreshStats();
            CurrentHP = Stats[Stat.Health];
            DisplayHP = CurrentHP;

            RegenTime = SEnvir.Now.AddMilliseconds(SEnvir.Random.Next((int)RegenDelay.TotalMilliseconds));
            ActionTime = SEnvir.Now;

            IsActive = true;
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

        public override void Process()
        {
            base.Process();

            if (Dead)
            {
                if (SEnvir.Now > DeadTime)
                {
                    Despawn();
                    return;
                }
                return;
            }

            // 主人不在了就消失
            if (Owner == null || Owner.Node == null || Owner.Dead || Owner.CurrentMap != CurrentMap)
            {
                Despawn();
                return;
            }

            // 没有附近玩家时减少处理
            if (NearByPlayers.Count == 0 && SeenByPlayers.Count == 0)
                return;

            // 执行 AI 行为
            ExecuteBehavior();
        }

        /// <summary>根据当前模式执行对应 AI 行为</summary>
        private void ExecuteBehavior()
        {
            switch (Mode)
            {
                case HeroMode.Follow:
                    HeroBehaviorFollow.Execute(this);
                    break;
                case HeroMode.Attack:
                    HeroBehaviorAttack.Execute(this);
                    break;
                case HeroMode.Defend:
                    HeroBehaviorDefend.Execute(this);
                    break;
                case HeroMode.Auto:
                    HeroBehaviorAuto.Execute(this);
                    break;
            }
        }

        // ======================== 移动/攻击辅助 ========================

        /// <summary>
        /// 公开的 MoveTo 封装
        /// </summary>
        public new void MoveTo(Point target)
        {
            base.MoveTo(target);
        }

        /// <summary>向随机方向走动</summary>
        public void RandomWalk()
        {
            var dir = (MirDirection)SEnvir.Random.Next(8);
            int rotation = SEnvir.Random.Next(2) == 0 ? 1 : -1;
            for (int d = 0; d < 8; d++)
            {
                if (Walk(dir)) return;
                dir = Functions.ShiftDirection(dir, rotation);
            }
            Turn((MirDirection)SEnvir.Random.Next(8));
        }

        /// <summary>英雄攻击目标</summary>
        public void HeroAttack(MapObject target)
        {
            if (target == null || target.Node == null || target.Dead) return;

            Direction = Functions.DirectionFromPoint(CurrentLocation, target.CurrentLocation);
            Broadcast(new S.ObjectAttack { ObjectID = ObjectID, Direction = Direction, Location = CurrentLocation });

            UpdateAttackTime();

            // 伤害计算
            int power = GetDC();
            if (Class == MirClass.Wizard || Class == MirClass.Taoist)
                power = Math.Max(power, GetMC());
            int damage = Math.Max(1, power - target.GetAC());
            if (damage > 0)
            {
                target.Attacked(this, damage, Element.None);
            }
        }

        /// <summary>获取英雄职业（从模板定义）</summary>
        public MirClass Class => Definition.Class;

        // ======================== 怪物方法重写 ========================

        public override void ProcessAI()
        {
            // 英雄不适用怪物的默认 AI 逻辑
        }

        public override void ProcessSearch() { }
        public override void ProcessRoam() { }
        public override void ProcessTarget() { }

        public override Packet GetInfoPacket(PlayerObject ob)
        {
            // 以玩家形态展示（类似假人）
            return new S.ObjectPlayer
            {
                ObjectID = ObjectID,
                Name = HeroName,
                NameColour = NameColour,
                Location = CurrentLocation,
                Direction = Direction,
                Dead = Dead,
                Class = Definition.Class,
                Gender = MirGender.Male,
                Poison = Poison,
                Buffs = Buffs.Where(x => x.Visible).Select(x => x.Type).ToList(),
                HairType = 0,
                HairColour = Color.Black,
                Weapon = 0,
                Shield = 0,
                Armour = 0,
                ArmourColour = Color.White,
                ArmourImage = 2,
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
                Name = HeroName,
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
            Drops = null;
            DeadTime = SEnvir.Now.AddSeconds(10);
            IsActive = false;
        }

        public override void OnSafeDespawn()
        {
            base.OnSafeDespawn();
            IsActive = false;
            HeroManager.ActiveHeroes.Remove(this);
        }

        public override void OnDespawned()
        {
            base.OnDespawned();
            IsActive = false;
            HeroManager.ActiveHeroes.Remove(this);
        }

        public override void CleanUp()
        {
            base.CleanUp();
            Definition = null!;
            Owner = null!;
        }

        // ======================== 战斗相关 ========================

        /// <summary>寻找附近的合适怪物</summary>
        public MonsterObject FindNearbyMonster(int maxDistance = 15, int levelTolerance = 10)
        {
            if (CurrentMap == null) return null;

            MonsterObject bestTarget = null;
            int bestDistance = int.MaxValue;

            foreach (var obj in CurrentMap.Objects)
            {
                if (obj.Race != ObjectType.Monster) continue;
                var mob = obj as MonsterObject;
                if (mob == null || mob == this || mob.Dead || mob.MonsterInfo == null) continue;
                if (mob.PetOwner != null) continue;

                int levelDiff = Math.Abs(mob.Level - HeroLevel);
                if (levelDiff > levelTolerance) continue;

                int dist = Functions.Distance(CurrentLocation, mob.CurrentLocation);
                if (dist > maxDistance || dist >= bestDistance) continue;

                bestDistance = dist;
                bestTarget = mob;
            }

            return bestTarget;
        }
    }
}
