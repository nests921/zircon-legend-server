using System;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Heroes.Behavior
{
    /// <summary>
    /// 攻击行为 — 优先攻击主人当前目标，否则自动寻找附近怪物
    /// </summary>
    public static class HeroBehaviorAttack
    {
        /// <summary>执行攻击</summary>
        public static void Execute(HeroInstance hero)
        {
            if (hero == null || hero.Dead || hero.CurrentMap == null) return;
            if (!hero.CanMove && !hero.CanAttack) return;

            var owner = hero.Owner;

            // 1. 优先攻击主人的目标
            if (owner != null && owner.LastAttackTarget != null && owner.LastAttackTarget.Node != null && !owner.LastAttackTarget.Dead &&
                owner.LastAttackTarget.CurrentMap == hero.CurrentMap &&
                Functions.InRange(hero.CurrentLocation, owner.LastAttackTarget.CurrentLocation, 15))
            {
                hero.Target = owner.LastAttackTarget;
            }

            // 2. 已有目标则继续攻击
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

            // 3. 无有效目标，自行寻找怪物
            hero.Target = null;
            var target = hero.FindNearbyMonster(15, 10);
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
                // 没找到怪物则回到主人身边
                FollowOwner(hero, owner);
            }
        }

        /// <summary>回到主人身边</summary>
        private static void FollowOwner(HeroInstance hero, PlayerObject? owner)
        {
            if (owner == null || owner.Node == null || owner.Dead || owner.CurrentMap != hero.CurrentMap)
                return;

            int dist = Functions.Distance(hero.CurrentLocation, owner.CurrentLocation);
            if (dist > 5 && hero.CanMove)
            {
                var targetPoint = Functions.Move(owner.CurrentLocation, owner.Direction, -1);
                hero.MoveTo(targetPoint);
            }
            else if (hero.CanMove && SEnvir.Random.Next(3) == 0)
            {
                hero.RandomWalk();
            }
        }
    }
}
