using System;
using System.Linq;
using Library;
using Server.Envir;

namespace Zircon.Server.Models.Bots.Behaviors
{
    /// <summary>
    /// 探索地图行为 — 随机选择地图上的有效单元格移动
    /// </summary>
    public static class BehaviorExplore
    {
        /// <summary>执行探索行为</summary>
        public static void Execute(BotPlayer bot)
        {
            if (bot == null || bot.Dead || bot.CurrentMap == null) return;
            if (!bot.CanMove) return;

            // 随机走动探索
            if (SEnvir.Random.Next(3) == 0)
            {
                // 走多步
                int steps = 1 + SEnvir.Random.Next(4);
                for (int i = 0; i < steps; i++)
                {
                    bot.RandomWalk();
                }
            }
            else
            {
                // 单步走动
                bot.RandomWalk();
            }

            // 偶尔转向
            if (SEnvir.Random.Next(10) == 0)
            {
                bot.Turn((MirDirection)SEnvir.Random.Next(8));
            }
        }
    }
}
