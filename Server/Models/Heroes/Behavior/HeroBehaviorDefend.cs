using System;
using System.Linq;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Heroes.Behavior
{
    /// <summary>
    /// 防御行为 — 攻击正在攻击主人的怪物
    /// </summary>
    public static class HeroBehaviorDefend
    {
        /// <summary>执行防御</summary>
        public static void Execute(HeroInstance hero)
        {
            if (hero == null || hero.Dead || hero.CurrentMap == null) return;
            if (!hero.CanMove && !hero.CanAttack) return;

            var owner = hero.Owner;
            if (owner == null || owner.Node == null || owner.Dead || owner.CurrentMap != hero.CurrentMap)
                return;

            // 1. 检查是否有怪物在攻击主人
            var attacker = FindOwnerAttacker(hero, owner);
            if (attacker != null)
            {
                hero.Target = attacker;

                if (Functions.InRange(hero.CurrentLocation, attacker.CurrentLocation, 2))
                {
                    if (hero.CanAttack)
                    {
                        hero.HeroAttack(attacker);
                    }
                }
                else
                {
                    hero.MoveTo(attacker.CurrentLocation);
                }
                return;
            }

            // 2. 没有怪物攻击主人则保持跟随
            hero.Target = null;
            int dist = Functions.Distance(hero.CurrentLocation, owner.CurrentLocation);
            if (dist > 3 && hero.CanMove)
            {
                var targetPoint = Functions.Move(owner.CurrentLocation, owner.Direction, -1);
                hero.MoveTo(targetPoint);
            }
            else
            {
                hero.Direction = Functions.DirectionFromPoint(hero.CurrentLocation, owner.CurrentLocation);
            }
        }

        /// <summary>寻找正在攻击主人的怪物</summary>
        private static MonsterObject? FindOwnerAttacker(HeroInstance hero, PlayerObject owner)
        {
            if (hero.CurrentMap == null) return null;

            MonsterObject? closest = null;
            int bestDist = int.MaxValue;

            foreach (var obj in hero.CurrentMap.Objects)
            {
                if (obj.Race != ObjectType.Monster) continue;
                var mob = obj as MonsterObject;
                if (mob == null || mob.Dead || mob.Target != owner) continue;

                int dist = Functions.Distance(hero.CurrentLocation, mob.CurrentLocation);
                if (dist > 15 || dist >= bestDist) continue;

                bestDist = dist;
                closest = mob;
            }

            return closest;
        }
    }
}
