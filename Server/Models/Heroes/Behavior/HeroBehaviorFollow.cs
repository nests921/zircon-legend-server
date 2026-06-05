using System;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Heroes.Behavior
{
    /// <summary>
    /// 跟随行为 — 英雄保持在主人 3 格范围内
    /// </summary>
    public static class HeroBehaviorFollow
    {
        /// <summary>执行跟随</summary>
        public static void Execute(HeroInstance hero)
        {
            if (hero == null || hero.Dead || hero.CurrentMap == null) return;
            if (!hero.CanMove) return;

            var owner = hero.Owner;
            if (owner == null || owner.Node == null || owner.Dead || owner.CurrentMap != hero.CurrentMap)
                return;

            int dist = Functions.Distance(hero.CurrentLocation, owner.CurrentLocation);

            // 在 3 格范围内则跟随主人方向
            if (dist <= 3)
            {
                // 面向主人方向
                hero.Direction = Functions.DirectionFromPoint(hero.CurrentLocation, owner.CurrentLocation);
                return;
            }

            // 超出范围则走向主人
            if (dist > 3 && hero.CanMove)
            {
                // 走向主人背后的位置
                var targetPoint = Functions.Move(owner.CurrentLocation, owner.Direction, -1);
                hero.MoveTo(targetPoint);
            }
        }
    }
}
