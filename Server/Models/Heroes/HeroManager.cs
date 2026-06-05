using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Library;
using Library.Network;
using Library.SystemModels;
using Server.Envir;

namespace Zircon.Server.Models.Heroes
{
    /// <summary>
    /// 英雄管理器 — 管理英雄模板定义和活跃英雄实例
    /// </summary>
    public static class HeroManager
    {
        /// <summary>英雄模板定义（HeroId -> Definition）</summary>
        public static readonly Dictionary<int, HeroDefinition> Definitions = new();

        /// <summary>当前活跃的英雄实例列表</summary>
        public static readonly List<HeroInstance> ActiveHeroes = new();

        /// <summary>每个玩家最多拥有的英雄数量</summary>
        public static int MaxHeroesPerPlayer = 3;

        /// <summary>模板定义文件目录</summary>
        private const string DefinitionsDir = "./datas/heroes/";

        /// <summary>是否已初始化</summary>
        private static bool _initialized = false;

        /// <summary>
        /// 初始化英雄管理器 — 加载所有模板定义
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            LoadDefinitions();
            LogService.Log($"[英雄系统] 初始化完成, 已加载 {Definitions.Count} 个英雄模板");
        }

        /// <summary>从 JSON 文件加载英雄模板定义</summary>
        private static void LoadDefinitions()
        {
            Definitions.Clear();

            if (!Directory.Exists(DefinitionsDir))
            {
                LogService.Log($"[英雄配置] 目录不存在: {DefinitionsDir}");
                return;
            }

            foreach (var file in Directory.GetFiles(DefinitionsDir, "*.json"))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var definition = System.Text.Json.JsonSerializer.Deserialize<HeroDefinition>(json);
                    if (definition != null && !string.IsNullOrEmpty(definition.Name))
                    {
                        Definitions[definition.HeroId] = definition;
                        LogService.Log($"[英雄配置] 加载模板: {definition.Name} (ID={definition.HeroId})");
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"[英雄配置] 加载失败: {file} - {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 玩家招募英雄
        /// </summary>
        /// <param name="player">招募玩家</param>
        /// <param name="heroDefId">英雄模板 ID</param>
        /// <param name="name">英雄名称</param>
        /// <returns>英雄实例，失败返回 null</returns>
        public static HeroInstance? RecruitHero(PlayerObject player, int heroDefId, string name)
        {
            if (player == null || player.Character?.Account == null) return null;

            // 检查玩家已有活跃英雄数量（简化版，不依赖数据库）
            int ownedCount = ActiveHeroes.Count(h => h.Owner == player);
            if (ownedCount >= MaxHeroesPerPlayer)
            {
                player.Connection?.ReceiveChat("你已经拥有太多英雄了！", MessageType.System);
                return null;
            }

            // 查找模板
            if (!Definitions.TryGetValue(heroDefId, out var definition))
            {
                player.Connection?.ReceiveChat("找不到该英雄模板！", MessageType.System);
                return null;
            }

            // 检查招募条件
            var condition = definition.RecruitCondition;
            if (player.Level < condition.RequiredLevel)
            {
                player.Connection?.ReceiveChat($"需要 {condition.RequiredLevel} 级才能招募此英雄！", MessageType.System);
                return null;
            }

            if (condition.GoldCost > 0 && player.Gold < condition.GoldCost)
            {
                player.Connection?.ReceiveChat($"需要 {condition.GoldCost} 金币才能招募此英雄！", MessageType.System);
                return null;
            }

            // 检查所需物品
            foreach (var itemReq in condition.RequiredItems)
            {
                bool hasItem = false;
                foreach (var invItem in player.Inventory)
                {
                    if (invItem == null || invItem.Info == null) continue;
                    if (invItem.Info.ItemName == itemReq.Key && invItem.Count >= itemReq.Value)
                    {
                        hasItem = true;
                        break;
                    }
                }
                if (!hasItem)
                {
                    player.Connection?.ReceiveChat($"需要 {itemReq.Key}x{itemReq.Value} 才能招募此英雄！", MessageType.System);
                    return null;
                }
            }

            // 扣除金币
            if (condition.GoldCost > 0)
            {
                player.Gold -= condition.GoldCost;
            }

            // 扣除物品
            foreach (var itemReq in condition.RequiredItems)
            {
                int remaining = itemReq.Value;
                for (int i = 0; i < player.Inventory.Length && remaining > 0; i++)
                {
                    var invItem = player.Inventory[i];
                    if (invItem == null || invItem.Info == null) continue;
                    if (invItem.Info.ItemName != itemReq.Key) continue;

                    int toRemove = Math.Min(remaining, (int)invItem.Count);
                    invItem.Count -= toRemove;
                    remaining -= toRemove;

                    if (invItem.Count <= 0)
                    {
                        player.Inventory[i] = null;
                        invItem.Delete();
                    }
                }
            }

            // 创建英雄实例
            var hero = new HeroInstance(definition, player, name);
            // TODO: 保存到数据库 (CharacterInfo 增加英雄列表)

            player.Connection?.ReceiveChat($"成功招募英雄 [{name}]！", MessageType.System);
            return hero;
        }

        /// <summary>
        /// 召唤英雄出战
        /// </summary>
        /// <param name="player">玩家</param>
        /// <param name="heroIndex">英雄索引</param>
        /// <returns>是否成功</returns>
        public static bool SummonHero(PlayerObject player, int heroIndex)
        {
            if (player == null || player.Character?.Account == null) return false;

            // 检查玩家是否已有出战的英雄
            var activeHero = ActiveHeroes.FirstOrDefault(h => h.Owner == player && h.IsActive);
            if (activeHero != null)
            {
                player.Connection?.ReceiveChat("你已经有一个出战的英雄了！", MessageType.System);
                return false;
            }

            // TODO: 从玩家已招募英雄列表中获取
            // 暂时使用简单逻辑：按 heroIndex 从 Definitions 创建英雄
            var defList = Definitions.Values.ToList();
            if (heroIndex < 0 || heroIndex >= defList.Count) return false;

            var definition = defList[heroIndex];
            var hero = new HeroInstance(definition, player, definition.Name);

            // 将英雄生成在玩家附近
            var spawnPoint = Functions.Move(player.CurrentLocation, player.Direction, -1);
            if (!hero.Spawn(player.CurrentMap.Info, spawnPoint))
            {
                player.Connection?.ReceiveChat("英雄召唤失败，没有足够空间！", MessageType.System);
                return false;
            }

            hero.IsActive = true;
            ActiveHeroes.Add(hero);
            player.Connection?.ReceiveChat($"英雄 [{hero.HeroName}] 已出战！", MessageType.System);
            return true;
        }

        /// <summary>
        /// 召回英雄
        /// </summary>
        public static void DismissHero(PlayerObject player)
        {
            if (player == null) return;

            var hero = ActiveHeroes.FirstOrDefault(h => h.Owner == player && h.IsActive);
            if (hero == null)
            {
                player.Connection?.ReceiveChat("你没有出战的英雄！", MessageType.System);
                return;
            }

            hero.Despawn();
            player.Connection?.ReceiveChat($"英雄 [{hero.HeroName}] 已召回！", MessageType.System);
        }

        /// <summary>
        /// 释放英雄（从已招募列表中删除）
        /// </summary>
        public static void ReleaseHero(PlayerObject player, int heroIndex)
        {
            if (player == null || player.Character?.Account == null) return;
            // TODO: 从数据库中删除英雄
            player.Connection?.ReceiveChat("英雄已释放！", MessageType.System);
        }

        /// <summary>
        /// 重新加载模板定义
        /// </summary>
        public static void ReloadDefinitions()
        {
            Definitions.Clear();
            LoadDefinitions();
        }
    }
}
