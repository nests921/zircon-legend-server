using System;
using System.Linq;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Bots.Behaviors
{
    /// <summary>
    /// 模拟PK行为 — 寻找附近另一个假人进行模拟对战
    /// </summary>
    public static class BehaviorPK
    {
        /// <summary>执行PK行为</summary>
        public static void Execute(BotPlayer bot)
        {
            if (bot == null || bot.Dead || bot.CurrentMap == null) return;
            if (bot.InSafeZone) return; // 安全区不PK

            if (!bot.CanMove && !bot.CanAttack) return;

            // 已经有目标则继续攻击
            if (bot.Target != null && bot.Target.Node != null && !bot.Target.Dead &&
                bot.Target.CurrentMap == bot.CurrentMap &&
                Functions.InRange(bot.CurrentLocation, bot.Target.CurrentLocation, 15))
            {
                if (Functions.InRange(bot.CurrentLocation, bot.Target.CurrentLocation, 2))
                {
                    if (bot.CanAttack)
                    {
                        bot.BotAttack(bot.Target);
                    }
                }
                else
                {
                    if (bot.CanMove)
                    {
                        bot.MoveTo(bot.Target.CurrentLocation);
                    }
                }
                return;
            }

            // 寻找附近的假人目标
            bot.Target = null;
            var targetBot = bot.FindNearbyBotForPk(15);
            if (targetBot != null)
            {
                bot.Target = targetBot;
                if (bot.CanMove && !Functions.InRange(bot.CurrentLocation, targetBot.CurrentLocation, 2))
                {
                    bot.MoveTo(targetBot.CurrentLocation);
                }
            }
            else
            {
                // 没找到PK目标就随机走动寻找
                if (bot.CanMove && SEnvir.Random.Next(3) == 0)
                {
                    bot.RandomWalk();
                }
            }
        }
    }
}
