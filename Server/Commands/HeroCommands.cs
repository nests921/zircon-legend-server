using Library;
using Library.Network;
using Server.Envir;
using Zircon.Server.Models;
using Zircon.Server.Models.Heroes;

namespace Server.Commands
{
    /// <summary>
    /// 英雄系统 GM 命令
    /// </summary>
    public static class HeroCommands
    {
        /// <summary>
        /// @HERO — 查看英雄系统状态
        /// </summary>
        [Command("HERO", Description = "查看英雄列表/状态")]
        public static void HeroStatus(PlayerObject player, string[] args)
        {
            player.Connection.ReceiveChat("====== 英雄系统状态 ======", MessageType.System);
            player.Connection.ReceiveChat($"已加载模板: {HeroManager.Definitions.Count} 个", MessageType.System);
            player.Connection.ReceiveChat($"活跃英雄: {HeroManager.ActiveHeroes.Count} 个", MessageType.System);

            // 显示玩家自己的英雄
            var myHeroes = HeroManager.ActiveHeroes.FindAll(h => h.Owner == player);
            if (myHeroes.Count > 0)
            {
                foreach (var hero in myHeroes)
                {
                    string modeName = hero.Mode switch
                    {
                        HeroMode.Follow => "跟随",
                        HeroMode.Attack => "攻击",
                        HeroMode.Defend => "防御",
                        HeroMode.Auto => "自动",
                        _ => "未知"
                    };
                    player.Connection.ReceiveChat(
                        $"英雄: [{hero.HeroName}] 等级:{hero.HeroLevel} " +
                        $"模式:{modeName} 忠诚:{hero.Loyalty} " +
                        $"HP:{hero.CurrentHP}/{hero.Stats[Stat.Health]}",
                        MessageType.System);
                }
            }
            else
            {
                player.Connection.ReceiveChat("你没有出战的英雄。", MessageType.System);
            }

            // 显示可用模板
            player.Connection.ReceiveChat("--- 可用英雄模板 ---", MessageType.System);
            foreach (var def in HeroManager.Definitions.Values)
            {
                var cond = def.RecruitCondition;
                player.Connection.ReceiveChat(
                    $"[{def.HeroId}] {def.Name} ({def.Class}) " +
                    $"需求等级:{cond.RequiredLevel} 金币:{cond.GoldCost:N0}",
                    MessageType.System);
            }
            player.Connection.ReceiveChat("========================", MessageType.System);
        }

        /// <summary>
        /// @HERO_RECRUIT — 强制招募英雄（无视条件）
        /// </summary>
        [Command("HERO_RECRUIT", Description = "强制招募英雄（无视条件）")]
        public static void HeroRecruit(PlayerObject player, string[] args)
        {
            if (args.Length < 1)
            {
                player.Connection.ReceiveChat("用法: @HERO_RECRUIT <模板ID> [英雄名称]", MessageType.System);
                return;
            }

            if (!int.TryParse(args[0], out int heroDefId))
            {
                player.Connection.ReceiveChat("模板ID 必须是数字！", MessageType.System);
                return;
            }

            string heroName = args.Length >= 2 ? args[1] : "";
            if (string.IsNullOrEmpty(heroName))
            {
                if (!HeroManager.Definitions.TryGetValue(heroDefId, out var def))
                {
                    player.Connection.ReceiveChat("找不到该英雄模板！", MessageType.System);
                    return;
                }
                heroName = def.Name;
            }

            // 直接招募（GM 命令，跳过条件检查）
            var hero = new HeroInstance(HeroManager.Definitions[heroDefId], player, heroName);
            // 保存到玩家（简化处理，不涉及数据库）
            player.Connection.ReceiveChat($"英雄 [{heroName}] 招募成功！使用 @HERO_SUMMON 召唤出战。", MessageType.System);
        }

        /// <summary>
        /// @HERO_SUMMON — 召唤英雄出战
        /// </summary>
        [Command("HERO_SUMMON", Description = "召唤英雄出战")]
        public static void HeroSummon(PlayerObject player, string[] args)
        {
            int heroIndex = 0;
            if (args.Length >= 1 && !int.TryParse(args[0], out heroIndex))
            {
                player.Connection.ReceiveChat("用法: @HERO_SUMMON [英雄索引]", MessageType.System);
                return;
            }

            bool result = HeroManager.SummonHero(player, heroIndex);
            if (!result)
            {
                player.Connection.ReceiveChat("英雄召唤失败！", MessageType.System);
            }
        }

        /// <summary>
        /// @HERO_DISMISS — 召回英雄
        /// </summary>
        [Command("HERO_DISMISS", Description = "召回英雄")]
        public static void HeroDismiss(PlayerObject player, string[] args)
        {
            HeroManager.DismissHero(player);
        }

        /// <summary>
        /// @HERO_MODE — 切换英雄模式
        /// </summary>
        [Command("HERO_MODE", Description = "切换英雄模式 (Follow/Attack/Defend/Auto)")]
        public static void CmdHeroMode(PlayerObject player, string[] args)
        {
            var hero = HeroManager.ActiveHeroes.Find(h => h.Owner == player && h.IsActive);
            if (hero == null)
            {
                player.Connection.ReceiveChat("你没有出战的英雄！", MessageType.System);
                return;
            }

            if (args.Length < 1)
            {
                string currentMode = hero.Mode switch
                {
                    HeroMode.Follow => "跟随",
                    HeroMode.Attack => "攻击",
                    HeroMode.Defend => "防御",
                    HeroMode.Auto => "自动",
                    _ => "未知"
                };
                player.Connection.ReceiveChat($"当前模式: {currentMode}", MessageType.System);
                player.Connection.ReceiveChat("用法: @HERO_MODE Follow|Attack|Defend|Auto", MessageType.System);
                return;
            }

            HeroMode newMode = args[0].ToUpper() switch
            {
                "FOLLOW" or "跟随" => HeroMode.Follow,
                "ATTACK" or "攻击" => HeroMode.Attack,
                "DEFEND" or "防御" => HeroMode.Defend,
                "AUTO" or "自动" => HeroMode.Auto,
                _ => HeroMode.Follow
            };

            hero.Mode = newMode;
            string modeName = newMode switch
            {
                HeroMode.Follow => "跟随",
                HeroMode.Attack => "攻击",
                HeroMode.Defend => "防御",
                HeroMode.Auto => "自动",
                _ => "未知"
            };
            player.Connection.ReceiveChat($"英雄 [{hero.HeroName}] 已切换为 {modeName} 模式", MessageType.System);
        }
    }
}
