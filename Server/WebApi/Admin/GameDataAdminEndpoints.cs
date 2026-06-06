using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library;
using Library.SystemModels;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 管理后台物品/怪物/技能数据端点
    /// </summary>
    public static class GameDataAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin")
                .RequireAuthorization();

            #region Items

            // 物品列表（分页+搜索）
            group.MapGet("/items", GetItems);

            // 物品详情
            group.MapGet("/items/{id:int}", GetItemDetail);

            // 更新物品
            group.MapPut("/items/{id:int}", UpdateItem);

            #endregion

            #region Monsters

            // 怪物列表（分页+搜索）
            group.MapGet("/monsters", GetMonsters);

            // 怪物详情
            group.MapGet("/monsters/{id:int}", GetMonsterDetail);

            // 更新怪物
            group.MapPut("/monsters/{id:int}", UpdateMonster);

            #endregion

            #region Skills

            // 技能列表（分页+搜索）
            group.MapGet("/skills", GetSkills);

            // 技能详情
            group.MapGet("/skills/{id:int}", GetSkillDetail);

            // 更新技能
            group.MapPut("/skills/{id:int}", UpdateSkill);

            #endregion
        }

        #region Items

        /// <summary>
        /// 分页查询物品
        /// </summary>
        private static IResult GetItems(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 50,
            string? search = null,
            string? type = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 200) pageSize = 50;

            var items = SEnvir.ItemInfoList?.Binding;
            if (items == null)
                return Results.Json(AdminApiResponse<PagedResponse<ItemListDto>>.Ok(
                    new PagedResponse<ItemListDto> { Page = page, PageSize = pageSize }));

            var query = items.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(i =>
                    i.ItemName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }
            if (!string.IsNullOrWhiteSpace(type))
            {
                query = query.Where(i =>
                    i.ItemType.ToString().Equals(type, StringComparison.OrdinalIgnoreCase));
            }

            var list = query.OrderBy(i => i.Index).ToList();
            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize);

            var result = paged.Select(i => new ItemListDto
            {
                Index = i.Index,
                Name = i.ItemName ?? "",
                Type = i.ItemType.ToString(),
                RequiredType = i.RequiredType.ToString(),
                RequiredAmount = i.RequiredAmount,
                RequiredClass = i.RequiredClass.ToString(),
                Price = i.Price,
                StackSize = i.StackSize,
                Weight = i.Weight,
                IsStartItem = i.StartItem
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<ItemListDto>>.Ok(
                new PagedResponse<ItemListDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 获取物品详情
        /// </summary>
        private static IResult GetItemDetail(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var item = FindItem(id);
            if (item == null)
                return Results.Json(AdminApiResponse<object>.Fail($"物品 #{id} 不存在"));

            return Results.Json(AdminApiResponse<object>.Ok(new ItemDetailDto
            {
                Index = item.Index,
                Name = item.ItemName ?? "",
                Type = item.ItemType.ToString(),
                RequiredType = item.RequiredType.ToString(),
                RequiredAmount = item.RequiredAmount,
                RequiredClass = item.RequiredClass.ToString(),
                RequiredGender = item.RequiredGender.ToString(),
                Price = item.Price,
                StackSize = item.StackSize,
                Shape = item.Shape,
                Effect = item.Effect.ToString(),
                Image = item.Image,
                Durability = item.Durability,
                Weight = item.Weight,
                SellRate = item.SellRate,
                IsStartItem = item.StartItem,
                CanRepair = item.CanRepair,
                CanSell = item.CanSell,
                CanStore = item.CanStore,
                CanTrade = item.CanTrade,
                CanDrop = item.CanDrop,
                CanDeathDrop = item.CanDeathDrop,
                CanAutoPot = item.CanAutoPot,
                Description = item.Description ?? "",
                Rarity = item.Rarity.ToString(),
                BuffIcon = item.BuffIcon,
                PartCount = item.PartCount,
                BlockMonsterDrop = item.BlockMonsterDrop
            }));
        }

        /// <summary>
        /// 更新物品
        /// </summary>
        private static IResult UpdateItem(
            ClaimsPrincipal user,
            int id,
            UpdateItemAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var item = FindItem(id);
            if (item == null)
                return Results.Json(AdminApiResponse<object>.Fail($"物品 #{id} 不存在"));

            try
            {
                if (request.Name != null) item.ItemName = request.Name;
                if (request.Type != null && Enum.TryParse<ItemType>(request.Type, out var itemType)) item.ItemType = itemType;
                if (request.RequiredType != null && Enum.TryParse<RequiredType>(request.RequiredType, out var reqType)) item.RequiredType = reqType;
                if (request.RequiredAmount.HasValue) item.RequiredAmount = request.RequiredAmount.Value;
                if (request.RequiredClass != null && Enum.TryParse<RequiredClass>(request.RequiredClass, out var reqClass)) item.RequiredClass = reqClass;
                if (request.RequiredGender != null && Enum.TryParse<RequiredGender>(request.RequiredGender, out var reqGender)) item.RequiredGender = reqGender;
                if (request.Price.HasValue) item.Price = request.Price.Value;
                if (request.StackSize.HasValue) item.StackSize = request.StackSize.Value;
                if (request.Shape.HasValue) item.Shape = request.Shape.Value;
                if (request.Effect != null && Enum.TryParse<ItemEffect>(request.Effect, out var effect)) item.Effect = effect;
                if (request.Image.HasValue) item.Image = request.Image.Value;
                if (request.Durability.HasValue) item.Durability = request.Durability.Value;
                if (request.Weight.HasValue) item.Weight = request.Weight.Value;
                if (request.SellRate.HasValue) item.SellRate = request.SellRate.Value;
                if (request.IsStartItem.HasValue) item.StartItem = request.IsStartItem.Value;
                if (request.CanRepair.HasValue) item.CanRepair = request.CanRepair.Value;
                if (request.CanSell.HasValue) item.CanSell = request.CanSell.Value;
                if (request.CanStore.HasValue) item.CanStore = request.CanStore.Value;
                if (request.CanTrade.HasValue) item.CanTrade = request.CanTrade.Value;
                if (request.CanDrop.HasValue) item.CanDrop = request.CanDrop.Value;
                if (request.CanDeathDrop.HasValue) item.CanDeathDrop = request.CanDeathDrop.Value;
                if (request.CanAutoPot.HasValue) item.CanAutoPot = request.CanAutoPot.Value;
                if (request.Description != null) item.Description = request.Description;
                if (request.Rarity != null && Enum.TryParse<Rarity>(request.Rarity, out var rarity)) item.Rarity = rarity;
                if (request.BuffIcon.HasValue) item.BuffIcon = request.BuffIcon.Value;
                if (request.PartCount.HasValue) item.PartCount = request.PartCount.Value;
                if (request.BlockMonsterDrop.HasValue) item.BlockMonsterDrop = request.BlockMonsterDrop.Value;

                LogService.Log($"[AdminAPI] 物品已更新: #{id} {item.ItemName}");
                return Results.Json(AdminApiResponse.Ok("物品更新成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"更新失败: {ex.Message}"));
            }
        }

        #endregion

        #region Monsters

        /// <summary>
        /// 分页查询怪物
        /// </summary>
        private static IResult GetMonsters(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 50,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 200) pageSize = 50;

            var monsters = SEnvir.MonsterInfoList?.Binding;
            if (monsters == null)
                return Results.Json(AdminApiResponse<PagedResponse<MonsterListDto>>.Ok(
                    new PagedResponse<MonsterListDto> { Page = page, PageSize = pageSize }));

            var query = monsters.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(m =>
                    m.MonsterName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }

            var list = query.OrderBy(m => m.Index).ToList();
            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize);

            var result = paged.Select(m => new MonsterListDto
            {
                Index = m.Index,
                Name = m.MonsterName ?? "",
                Level = m.Level,
                IsBoss = m.IsBoss,
                Experience = (int)m.Experience,
                ViewRange = m.ViewRange,
                AI = m.AI,
                Undead = m.Undead
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<MonsterListDto>>.Ok(
                new PagedResponse<MonsterListDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 获取怪物详情
        /// </summary>
        private static IResult GetMonsterDetail(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var monster = FindMonster(id);
            if (monster == null)
                return Results.Json(AdminApiResponse<object>.Fail($"怪物 #{id} 不存在"));

            return Results.Json(AdminApiResponse<object>.Ok(new MonsterDetailDto
            {
                Index = monster.Index,
                Name = monster.MonsterName ?? "",
                Level = monster.Level,
                IsBoss = monster.IsBoss,
                Experience = (int)monster.Experience,
                ViewRange = monster.ViewRange,
                AI = monster.AI,
                AttackDelay = monster.AttackDelay,
                MoveDelay = monster.MoveDelay,
                CoolEye = monster.CoolEye,
                Undead = monster.Undead,
                CanPush = monster.CanPush,
                CanTame = monster.CanTame,
                Image = (int)monster.Image
            }));
        }

        /// <summary>
        /// 更新怪物
        /// </summary>
        private static IResult UpdateMonster(
            ClaimsPrincipal user,
            int id,
            UpdateMonsterAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var monster = FindMonster(id);
            if (monster == null)
                return Results.Json(AdminApiResponse<object>.Fail($"怪物 #{id} 不存在"));

            try
            {
                if (request.Name != null) monster.MonsterName = request.Name;
                if (request.Level.HasValue) monster.Level = request.Level.Value;
                if (request.IsBoss.HasValue) monster.IsBoss = request.IsBoss.Value;
                if (request.Experience.HasValue) monster.Experience = request.Experience.Value;
                if (request.ViewRange.HasValue) monster.ViewRange = request.ViewRange.Value;
                if (request.AI.HasValue) monster.AI = request.AI.Value;
                if (request.AttackDelay.HasValue) monster.AttackDelay = request.AttackDelay.Value;
                if (request.MoveDelay.HasValue) monster.MoveDelay = request.MoveDelay.Value;
                if (request.CoolEye.HasValue) monster.CoolEye = request.CoolEye.Value;
                if (request.Undead.HasValue) monster.Undead = request.Undead.Value;
                if (request.CanPush.HasValue) monster.CanPush = request.CanPush.Value;
                if (request.CanTame.HasValue) monster.CanTame = request.CanTame.Value;
                if (request.Image.HasValue)
                    monster.Image = (MonsterImage)Enum.ToObject(typeof(MonsterImage), request.Image.Value);

                LogService.Log($"[AdminAPI] 怪物已更新: #{id} {monster.MonsterName}");
                return Results.Json(AdminApiResponse.Ok("怪物更新成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"更新失败: {ex.Message}"));
            }
        }

        #endregion

        #region Skills

        /// <summary>
        /// 分页查询技能
        /// </summary>
        private static IResult GetSkills(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 50,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 200) pageSize = 50;

            var magics = SEnvir.MagicInfoList?.Binding;
            if (magics == null)
                return Results.Json(AdminApiResponse<PagedResponse<SkillListDto>>.Ok(
                    new PagedResponse<SkillListDto> { Page = page, PageSize = pageSize }));

            var query = magics.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(s =>
                    s.Name?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }

            var list = query.OrderBy(s => s.Index).ToList();
            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize);

            var result = paged.Select(s => new SkillListDto
            {
                Index = s.Index,
                Name = s.Name ?? "",
                Class = s.Class.ToString(),
                School = s.School.ToString(),
                BaseCost = s.BaseCost,
                LevelCost = s.LevelCost,
                Delay = s.Delay,
                Icon = s.Icon
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<SkillListDto>>.Ok(
                new PagedResponse<SkillListDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 获取技能详情
        /// </summary>
        private static IResult GetSkillDetail(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var magic = FindMagic(id);
            if (magic == null)
                return Results.Json(AdminApiResponse<object>.Fail($"技能 #{id} 不存在"));

            return Results.Json(AdminApiResponse<object>.Ok(new SkillDetailDto
            {
                Index = magic.Index,
                Name = magic.Name ?? "",
                Class = magic.Class.ToString(),
                School = magic.School.ToString(),
                BaseCost = magic.BaseCost,
                LevelCost = magic.LevelCost,
                Delay = magic.Delay,
                Icon = magic.Icon,
                Description = magic.Description ?? "",
                NeedLevel1 = magic.NeedLevel1,
                NeedLevel2 = magic.NeedLevel2,
                NeedLevel3 = magic.NeedLevel3
            }));
        }

        /// <summary>
        /// 更新技能
        /// </summary>
        private static IResult UpdateSkill(
            ClaimsPrincipal user,
            int id,
            UpdateSkillAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var magic = FindMagic(id);
            if (magic == null)
                return Results.Json(AdminApiResponse<object>.Fail($"技能 #{id} 不存在"));

            try
            {
                if (request.Name != null) magic.Name = request.Name;
                if (request.BaseCost.HasValue) magic.BaseCost = request.BaseCost.Value;
                if (request.LevelCost.HasValue) magic.LevelCost = request.LevelCost.Value;
                if (request.Delay.HasValue) magic.Delay = request.Delay.Value;
                if (request.Icon.HasValue) magic.Icon = request.Icon.Value;
                if (request.Description != null) magic.Description = request.Description;
                if (request.NeedLevel1.HasValue) magic.NeedLevel1 = request.NeedLevel1.Value;
                if (request.NeedLevel2.HasValue) magic.NeedLevel2 = request.NeedLevel2.Value;
                if (request.NeedLevel3.HasValue) magic.NeedLevel3 = request.NeedLevel3.Value;

                LogService.Log($"[AdminAPI] 技能已更新: #{id} {magic.Name}");
                return Results.Json(AdminApiResponse.Ok("技能更新成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"更新失败: {ex.Message}"));
            }
        }

        #endregion

        #region Helpers

        private static ItemInfo? FindItem(int id)
        {
            var items = SEnvir.ItemInfoList?.Binding;
            if (items == null) return null;
            foreach (var item in items)
            {
                if (item.Index == id) return item;
            }
            return null;
        }

        private static MonsterInfo? FindMonster(int id)
        {
            var monsters = SEnvir.MonsterInfoList?.Binding;
            if (monsters == null) return null;
            foreach (var monster in monsters)
            {
                if (monster.Index == id) return monster;
            }
            return null;
        }

        private static MagicInfo? FindMagic(int id)
        {
            var magics = SEnvir.MagicInfoList?.Binding;
            if (magics == null) return null;
            foreach (var magic in magics)
            {
                if (magic.Index == id) return magic;
            }
            return null;
        }

        #endregion
    }

    #region DTOs

    // ---- Items ----
    public class ItemListDto
    {
        [JsonPropertyName("index")] public int Index { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("type")] public string Type { get; set; } = "";
        [JsonPropertyName("requiredType")] public string RequiredType { get; set; } = "";
        [JsonPropertyName("requiredAmount")] public int RequiredAmount { get; set; }
        [JsonPropertyName("requiredClass")] public string RequiredClass { get; set; } = "All";
        [JsonPropertyName("price")] public int Price { get; set; }
        [JsonPropertyName("stackSize")] public int StackSize { get; set; }
        [JsonPropertyName("weight")] public int Weight { get; set; }
        [JsonPropertyName("isStartItem")] public bool IsStartItem { get; set; }
    }

    public class ItemDetailDto : ItemListDto
    {
        [JsonPropertyName("requiredClass")] public string RequiredClass { get; set; } = "";
        [JsonPropertyName("requiredGender")] public string RequiredGender { get; set; } = "";
        [JsonPropertyName("shape")] public int Shape { get; set; }
        [JsonPropertyName("effect")] public string Effect { get; set; } = "";
        [JsonPropertyName("image")] public int Image { get; set; }
        [JsonPropertyName("durability")] public int Durability { get; set; }
        [JsonPropertyName("sellRate")] public decimal SellRate { get; set; }
        [JsonPropertyName("canRepair")] public bool CanRepair { get; set; }
        [JsonPropertyName("canSell")] public bool CanSell { get; set; }
        [JsonPropertyName("canStore")] public bool CanStore { get; set; }
        [JsonPropertyName("canTrade")] public bool CanTrade { get; set; }
        [JsonPropertyName("canDrop")] public bool CanDrop { get; set; }
        [JsonPropertyName("canDeathDrop")] public bool CanDeathDrop { get; set; }
        [JsonPropertyName("canAutoPot")] public bool CanAutoPot { get; set; }
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("rarity")] public string Rarity { get; set; } = "";
        [JsonPropertyName("buffIcon")] public int BuffIcon { get; set; }
        [JsonPropertyName("partCount")] public int PartCount { get; set; }
        [JsonPropertyName("blockMonsterDrop")] public bool BlockMonsterDrop { get; set; }
    }

    public class UpdateItemAdminRequest
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("requiredType")] public string? RequiredType { get; set; }
        [JsonPropertyName("requiredAmount")] public int? RequiredAmount { get; set; }
        [JsonPropertyName("requiredClass")] public string? RequiredClass { get; set; }
        [JsonPropertyName("requiredGender")] public string? RequiredGender { get; set; }
        [JsonPropertyName("price")] public int? Price { get; set; }
        [JsonPropertyName("stackSize")] public int? StackSize { get; set; }
        [JsonPropertyName("shape")] public int? Shape { get; set; }
        [JsonPropertyName("effect")] public string? Effect { get; set; }
        [JsonPropertyName("image")] public int? Image { get; set; }
        [JsonPropertyName("durability")] public int? Durability { get; set; }
        [JsonPropertyName("weight")] public int? Weight { get; set; }
        [JsonPropertyName("sellRate")] public decimal? SellRate { get; set; }
        [JsonPropertyName("isStartItem")] public bool? IsStartItem { get; set; }
        [JsonPropertyName("canRepair")] public bool? CanRepair { get; set; }
        [JsonPropertyName("canSell")] public bool? CanSell { get; set; }
        [JsonPropertyName("canStore")] public bool? CanStore { get; set; }
        [JsonPropertyName("canTrade")] public bool? CanTrade { get; set; }
        [JsonPropertyName("canDrop")] public bool? CanDrop { get; set; }
        [JsonPropertyName("canDeathDrop")] public bool? CanDeathDrop { get; set; }
        [JsonPropertyName("canAutoPot")] public bool? CanAutoPot { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("rarity")] public string? Rarity { get; set; }
        [JsonPropertyName("buffIcon")] public int? BuffIcon { get; set; }
        [JsonPropertyName("partCount")] public int? PartCount { get; set; }
        [JsonPropertyName("blockMonsterDrop")] public bool? BlockMonsterDrop { get; set; }
    }

    // ---- Monsters ----
    public class MonsterListDto
    {
        [JsonPropertyName("index")] public int Index { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("level")] public int Level { get; set; }
        [JsonPropertyName("isBoss")] public bool IsBoss { get; set; }
        [JsonPropertyName("experience")] public int Experience { get; set; }
        [JsonPropertyName("viewRange")] public int ViewRange { get; set; }
        [JsonPropertyName("ai")] public int AI { get; set; }
        [JsonPropertyName("undead")] public bool Undead { get; set; }
    }

    public class MonsterDetailDto : MonsterListDto
    {
        [JsonPropertyName("attackDelay")] public int AttackDelay { get; set; }
        [JsonPropertyName("moveDelay")] public int MoveDelay { get; set; }
        [JsonPropertyName("coolEye")] public int CoolEye { get; set; }
        [JsonPropertyName("canPush")] public bool CanPush { get; set; }
        [JsonPropertyName("canTame")] public bool CanTame { get; set; }
        [JsonPropertyName("image")] public int Image { get; set; }
    }

    public class UpdateMonsterAdminRequest
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("level")] public int? Level { get; set; }
        [JsonPropertyName("isBoss")] public bool? IsBoss { get; set; }
        [JsonPropertyName("experience")] public long? Experience { get; set; }
        [JsonPropertyName("viewRange")] public int? ViewRange { get; set; }
        [JsonPropertyName("ai")] public int? AI { get; set; }
        [JsonPropertyName("attackDelay")] public int? AttackDelay { get; set; }
        [JsonPropertyName("moveDelay")] public int? MoveDelay { get; set; }
        [JsonPropertyName("coolEye")] public int? CoolEye { get; set; }
        [JsonPropertyName("undead")] public bool? Undead { get; set; }
        [JsonPropertyName("canPush")] public bool? CanPush { get; set; }
        [JsonPropertyName("canTame")] public bool? CanTame { get; set; }
        [JsonPropertyName("image")] public int? Image { get; set; }
    }

    // ---- Skills ----
    public class SkillListDto
    {
        [JsonPropertyName("index")] public int Index { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("class")] public string Class { get; set; } = "";
        [JsonPropertyName("school")] public string School { get; set; } = "";
        [JsonPropertyName("baseCost")] public int BaseCost { get; set; }
        [JsonPropertyName("levelCost")] public int LevelCost { get; set; }
        [JsonPropertyName("delay")] public int Delay { get; set; }
        [JsonPropertyName("icon")] public int Icon { get; set; }
    }

    public class SkillDetailDto : SkillListDto
    {
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("needLevel1")] public int NeedLevel1 { get; set; }
        [JsonPropertyName("needLevel2")] public int NeedLevel2 { get; set; }
        [JsonPropertyName("needLevel3")] public int NeedLevel3 { get; set; }
    }

    public class UpdateSkillAdminRequest
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("baseCost")] public int? BaseCost { get; set; }
        [JsonPropertyName("levelCost")] public int? LevelCost { get; set; }
        [JsonPropertyName("delay")] public int? Delay { get; set; }
        [JsonPropertyName("icon")] public int? Icon { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("needLevel1")] public int? NeedLevel1 { get; set; }
        [JsonPropertyName("needLevel2")] public int? NeedLevel2 { get; set; }
        [JsonPropertyName("needLevel3")] public int? NeedLevel3 { get; set; }
    }

    #endregion
}
