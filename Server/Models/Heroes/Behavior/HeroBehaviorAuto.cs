using System;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Heroes.Behavior
{
    /// <summary>
    /// 全自动行为 — 自主练级、吃药、回主人身边
    /// </summary>
    public static class HeroBehaviorAuto
    {
        private static readonly TimeSpan HpPotionCooldown = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan MpPotionCooldown = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan ReturnToOwnerInterval = TimeSpan.FromSeconds(30);

        /// <summary>执行全自动行为</summary>
        public static void Execute(HeroInstance hero)
        {
            if (hero == null || hero.Dead || hero.CurrentMap == null) return;
            if (!hero.CanMove && !hero.CanAttack) return;

            var owner = hero.Owner;
            if (owner == null || owner.Node == null || owner.Dead || owner.CurrentMap != hero.CurrentMap)
                return;

            // 1. 自动吃药（低血量/低魔法时）
            AutoPotion(hero);

            // 2. 检查是否需要回主人身边（距离过远或定时返回）
            int distToOwner = Functions.Distance(hero.CurrentLocation, owner.CurrentLocation);
            if (distToOwner > 12)
            {
                ReturnToOwner(hero, owner);
                return;
            }

            // 3. 有目标则攻击
            if (hero.Target != null && hero.Target.Node != null && !hero.Target.Dead &&
                hero.Target.CurrentMap == hero.CurrentMap &&
                Functions.InRange(hero.CurrentLocation, hero.Target.CurrentLocation, 15))
            {
                if (Functions.InRange(hero.CurrentLocation, hero.Target.CurrentLocation, 2))
                {
                    if (hero.CanAttack)
                    {
                        hero.HeroAttack(hero.Target);
                    }
                }
                else
                {
                    hero.MoveTo(hero.Target.CurrentLocation);
                }
                return;
            }

            // 4. 找怪
            hero.Target = null;
            var target = hero.FindNearbyMonster(12, 8);
            if (target != null)
            {
                hero.Target = target;
                hero.Direction = Functions.DirectionFromPoint(hero.CurrentLocation, target.CurrentLocation);

                if (!Functions.InRange(hero.CurrentLocation, target.CurrentLocation, 2))
                {
                    hero.MoveTo(target.CurrentLocation);
                }
            }
            else
            {
                // 5. 没怪时随机走动或回主人身边
                if (distToOwner > 5 && hero.CanMove)
                {
                    ReturnToOwner(hero, owner);
                }
                else if (hero.CanMove && SEnvir.Random.Next(4) == 0)
                {
                    hero.RandomWalk();
                }
            }
        }

        /// <summary>自动使用血瓶/蓝瓶</summary>
        private static void AutoPotion(HeroInstance hero)
        {
            int hpPercent = hero.Stats[Stat.Health] > 0
                ? hero.CurrentHP * 100 / hero.Stats[Stat.Health]
                : 100;

            int mpPercent = hero.Stats[Stat.Mana] > 0
                ? hero.CurrentMP * 100 / hero.Stats[Stat.Mana]
                : 100;

            // HP < 40% 吃血
            if (hpPercent < 40)
            {
                // 英雄没有背包，这部分依赖主人自动喂药或通过回调
                // 此处仅作标记，实际由主人通过 AutoPotionLink 处理
            }

            // MP < 30% 吃蓝
            if (mpPercent < 30)
            {
                // 同上
            }
        }

        /// <summary>回到主人身边</summary>
        private static void ReturnToOwner(HeroInstance hero, PlayerObject owner)
        {
            var targetPoint = Functions.Move(owner.CurrentLocation, owner.Direction, -1);
            hero.MoveTo(targetPoint);
        }
    }
}
