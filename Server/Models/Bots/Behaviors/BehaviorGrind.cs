using System;
using System.Linq;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Bots.Behaviors
{
    /// <summary>
    /// 打怪练级行为 — 在附近寻找合适怪物并攻击
    /// </summary>
    public static class BehaviorGrind
    {
        /// <summary>执行打怪行为</summary>
        public static void Execute(BotPlayer bot)
        {
            if (bot == null || bot.Dead || bot.CurrentMap == null) return;
            if (!bot.CanMove && !bot.CanAttack) return;

            // 有目标且目标有效则继续攻击
            if (bot.Target != null && bot.Target.Node != null && !bot.Target.Dead &&
                bot.Target.CurrentMap == bot.CurrentMap &&
                Functions.InRange(bot.CurrentLocation, bot.Target.CurrentLocation, 15))
            {
                // 在攻击范围内则攻击
                if (Functions.InRange(bot.CurrentLocation, bot.Target.CurrentLocation, 2))
                {
                    if (bot.CanAttack)
                    {
                        bot.BotAttack(bot.Target);
                    }
                }
                else
                {
                    // 走向目标
                    bot.MoveTo(bot.Target.CurrentLocation);
                }
                return;
            }

            // 无有效目标，寻找新目标
            bot.Target = null;
            var target = bot.FindNearbyMonster(15, 5);
            if (target != null)
            {
                bot.Target = target;
                bot.Direction = Functions.DirectionFromPoint(bot.CurrentLocation, target.CurrentLocation);

                // 走向目标
                if (!Functions.InRange(bot.CurrentLocation, target.CurrentLocation, 2))
                {
                    bot.MoveTo(target.CurrentLocation);
                }
            }
            else
            {
                // 没找到怪物就随机走动
                if (bot.CanMove && SEnvir.Random.Next(3) == 0)
                {
                    bot.RandomWalk();
                }
            }
        }
    }
}
