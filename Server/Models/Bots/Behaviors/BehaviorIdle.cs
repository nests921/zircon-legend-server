using System;
using System.Linq;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Bots.Behaviors
{
    /// <summary>
    /// 安全区挂机行为 — 80%站立/15%走动/5%聊天（聊天由 BotPlayer.TryChat 统一处理）
    /// </summary>
    public static class BehaviorIdle
    {
        /// <summary>执行挂机行为</summary>
        public static void Execute(BotPlayer bot)
        {
            if (bot == null || bot.Dead || bot.CurrentMap == null) return;
            if (!bot.CanMove) return;

            // 确保在安全区
            if (!bot.InSafeZone)
            {
                // 如果不在安全区，尝试往安全区方向走
                if (bot.CurrentCell != null && bot.CurrentCell.SafeZone == null)
                {
                    // 随机概率走动
                    if (SEnvir.Random.Next(5) == 0)
                    {
                        bot.RandomWalk();
                    }
                }
                return;
            }

            // 安全区内行为
            int roll = SEnvir.Random.Next(100);

            if (roll < 80)
            {
                // 80% 站立 — 什么都不做
                // 偶尔转向看起来更真实
                if (SEnvir.Random.Next(20) == 0)
                {
                    bot.Turn((MirDirection)SEnvir.Random.Next(8));
                }
            }
            else if (roll < 95)
            {
                // 15% 小范围走动
                for (int i = 0; i < 3; i++)
                {
                    bot.RandomWalk();
                }
            }
            // 5% 什么都不做（聊天由 TryChat 处理）
        }
    }
}
