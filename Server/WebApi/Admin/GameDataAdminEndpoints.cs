using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library;
using Library.SystemModels;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;
using MirDB;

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

            // 创建物品
            group.MapPost("/items", CreateItem);

            // 删除物品
            group.MapDelete("/items/{id:int}", DeleteItem);

            // 批量删除物品
            group.MapPost("/items/batch-delete", BatchDeleteItems);

            #endregion

            #region Monsters

            // 怪物列表（分页+搜索）
            group.MapGet("/monsters", GetMonsters);

            // 怪物详情
            group.MapGet("/monsters/{id:int}", GetMonsterDetail);

            // 更新怪物
            group.MapPut("/monsters/{id:int}", UpdateMonster);

            // 创建怪物
            group.MapPost("/monsters", CreateMonster);

            // 删除怪物
            group.MapDelete("/monsters/{id:int}", DeleteMonster);

            // 批量删除怪物
            group.MapPost("/monsters/batch-delete", BatchDeleteMonsters);

            #endregion

            #region Skills

            // 技能列表（分页+搜索）
            group.MapGet("/skills", GetSkills);

            // 技能详情
            group.MapGet("/skills/{id:int}", GetSkillDetail);

            // 更新技能
            group.MapPut("/skills/{id:int}", UpdateSkill);

            // 创建技能
            group.MapPost("/skills", CreateSkill);

            // 删除技能
            group.MapDelete("/skills/{id:int}", DeleteSkill);

            // 批量删除技能
            group.MapPost("/skills/batch-delete", BatchDeleteSkills);

            #endregion

            #region Maps

            // 地图列表
            group.MapGet("/maps", GetAdminMaps);

            // 地图详情
            group.MapGet("/maps/{id:int}", GetAdminMapDetail);

            // 更新地图
            group.MapPut("/maps/{id:int}", UpdateAdminMap);

            // 创建地图
            group.MapPost("/maps", CreateMap);

            // 删除地图
            group.MapDelete("/maps/{id:int}", DeleteMap);

            // 批量删除地图
            group.MapPost("/maps/batch-delete", BatchDeleteMaps);

            #endregion

            #region NPCs

            // NPC列表
            group.MapGet("/npcs", GetAdminNpcs);

            // NPC详情
            group.MapGet("/npcs/{id:int}", GetAdminNpcDetail);

            // 更新NPC
            group.MapPut("/npcs/{id:int}", UpdateAdminNpc);

            // 创建NPC
            group.MapPost("/npcs", CreateNpc);

            // 删除NPC
            group.MapDelete("/npcs/{id:int}", DeleteNpc);

            // 批量删除NPC
            group.MapPost("/npcs/batch-delete", BatchDeleteNpcs);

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
            if (pageSize < 1) pageSize = 50;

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

        /// <summary>
        /// 创建物品
        /// </summary>
        private static IResult CreateItem(
            ClaimsPrincipal user,
            UpdateItemAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                if (string.IsNullOrWhiteSpace(request.Name))
                    return Results.Json(AdminApiResponse<object>.Fail("物品名称不能为空"));

                var item = SEnvir.ItemInfoList.CreateNewObject();
                item.ItemName = request.Name;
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

                LogService.Log($"[AdminAPI] 物品已创建: #{item.Index} {item.ItemName}");

                return Results.Json(AdminApiResponse<object>.Ok(new ItemListDto
                {
                    Index = item.Index,
                    Name = item.ItemName ?? "",
                    Type = item.ItemType.ToString(),
                    RequiredType = item.RequiredType.ToString(),
                    RequiredAmount = item.RequiredAmount,
                    RequiredClass = item.RequiredClass.ToString(),
                    Price = item.Price,
                    StackSize = item.StackSize,
                    Weight = item.Weight,
                    IsStartItem = item.StartItem
                }, "物品创建成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"创建失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 删除物品
        /// </summary>
        private static IResult DeleteItem(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var item = FindItem(id);
                if (item == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"物品 #{id} 不存在"));

                var name = item.ItemName;
                item.Delete();

                LogService.Log($"[AdminAPI] 物品已删除: #{id} {name}");
                return Results.Json(AdminApiResponse.Ok("物品删除成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"删除失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 批量删除物品
        /// </summary>
        private static IResult BatchDeleteItems(
            ClaimsPrincipal user,
            BatchDeleteAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Ids == null || request.Ids.Count == 0)
                return Results.Json(AdminApiResponse<object>.Fail("请提供要删除的ID列表"));

            try
            {
                var items = SEnvir.ItemInfoList?.Binding;
                if (items == null)
                    return Results.Json(AdminApiResponse.Ok("无可删除的物品"));

                int count = 0;
                var errors = new List<string>();

                foreach (var id in request.Ids)
                {
                    var item = FindItem(id);
                    if (item == null)
                    {
                        errors.Add($"物品 #{id} 不存在");
                        continue;
                    }

                    item.Delete();
                    count++;
                }

                LogService.Log($"[AdminAPI] 批量删除物品: 成功{count}个，失败{errors.Count}个");
                return Results.Json(AdminApiResponse<object>.Ok(new { deletedCount = count, errors }, $"成功删除 {count} 个物品"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"批量删除失败: {ex.Message}"));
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
            if (pageSize < 1) pageSize = 50;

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

        /// <summary>
        /// 创建怪物
        /// </summary>
        private static IResult CreateMonster(
            ClaimsPrincipal user,
            UpdateMonsterAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                if (string.IsNullOrWhiteSpace(request.Name))
                    return Results.Json(AdminApiResponse<object>.Fail("怪物名称不能为空"));

                var monster = SEnvir.MonsterInfoList.CreateNewObject();
                monster.MonsterName = request.Name;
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

                LogService.Log($"[AdminAPI] 怪物已创建: #{monster.Index} {monster.MonsterName}");

                return Results.Json(AdminApiResponse<object>.Ok(new MonsterListDto
                {
                    Index = monster.Index,
                    Name = monster.MonsterName ?? "",
                    Level = monster.Level,
                    IsBoss = monster.IsBoss,
                    Experience = (int)monster.Experience,
                    ViewRange = monster.ViewRange,
                    AI = monster.AI,
                    Undead = monster.Undead
                }, "怪物创建成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"创建失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 删除怪物
        /// </summary>
        private static IResult DeleteMonster(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var monster = FindMonster(id);
                if (monster == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"怪物 #{id} 不存在"));

                var name = monster.MonsterName;
                monster.Delete();

                LogService.Log($"[AdminAPI] 怪物已删除: #{id} {name}");
                return Results.Json(AdminApiResponse.Ok("怪物删除成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"删除失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 批量删除怪物
        /// </summary>
        private static IResult BatchDeleteMonsters(
            ClaimsPrincipal user,
            BatchDeleteAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Ids == null || request.Ids.Count == 0)
                return Results.Json(AdminApiResponse<object>.Fail("请提供要删除的ID列表"));

            try
            {
                var monsters = SEnvir.MonsterInfoList?.Binding;
                if (monsters == null)
                    return Results.Json(AdminApiResponse.Ok("无可删除的怪物"));

                int count = 0;
                var errors = new List<string>();

                foreach (var id in request.Ids)
                {
                    var monster = FindMonster(id);
                    if (monster == null)
                    {
                        errors.Add($"怪物 #{id} 不存在");
                        continue;
                    }

                    monster.Delete();
                    count++;
                }

                LogService.Log($"[AdminAPI] 批量删除怪物: 成功{count}个，失败{errors.Count}个");
                return Results.Json(AdminApiResponse<object>.Ok(new { deletedCount = count, errors }, $"成功删除 {count} 个怪物"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"批量删除失败: {ex.Message}"));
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
            if (pageSize < 1) pageSize = 50;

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

        /// <summary>
        /// 创建技能
        /// </summary>
        private static IResult CreateSkill(
            ClaimsPrincipal user,
            UpdateSkillAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                if (string.IsNullOrWhiteSpace(request.Name))
                    return Results.Json(AdminApiResponse<object>.Fail("技能名称不能为空"));

                var magic = SEnvir.MagicInfoList.CreateNewObject();
                magic.Name = request.Name;
                if (request.Class != null && Enum.TryParse<MirClass>(request.Class, out var mirClass)) magic.Class = mirClass;
                if (request.School != null && Enum.TryParse<MagicSchool>(request.School, out var school)) magic.School = school;
                if (request.BaseCost.HasValue) magic.BaseCost = request.BaseCost.Value;
                if (request.LevelCost.HasValue) magic.LevelCost = request.LevelCost.Value;
                if (request.Delay.HasValue) magic.Delay = request.Delay.Value;
                if (request.Icon.HasValue) magic.Icon = request.Icon.Value;
                if (request.Description != null) magic.Description = request.Description;
                if (request.NeedLevel1.HasValue) magic.NeedLevel1 = request.NeedLevel1.Value;
                if (request.NeedLevel2.HasValue) magic.NeedLevel2 = request.NeedLevel2.Value;
                if (request.NeedLevel3.HasValue) magic.NeedLevel3 = request.NeedLevel3.Value;

                LogService.Log($"[AdminAPI] 技能已创建: #{magic.Index} {magic.Name}");

                return Results.Json(AdminApiResponse<object>.Ok(new SkillListDto
                {
                    Index = magic.Index,
                    Name = magic.Name ?? "",
                    Class = magic.Class.ToString(),
                    School = magic.School.ToString(),
                    BaseCost = magic.BaseCost,
                    LevelCost = magic.LevelCost,
                    Delay = magic.Delay,
                    Icon = magic.Icon
                }, "技能创建成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"创建失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 删除技能
        /// </summary>
        private static IResult DeleteSkill(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var magic = FindMagic(id);
                if (magic == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"技能 #{id} 不存在"));

                var name = magic.Name;
                magic.Delete();

                LogService.Log($"[AdminAPI] 技能已删除: #{id} {name}");
                return Results.Json(AdminApiResponse.Ok("技能删除成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"删除失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 批量删除技能
        /// </summary>
        private static IResult BatchDeleteSkills(
            ClaimsPrincipal user,
            BatchDeleteAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Ids == null || request.Ids.Count == 0)
                return Results.Json(AdminApiResponse<object>.Fail("请提供要删除的ID列表"));

            try
            {
                var magics = SEnvir.MagicInfoList?.Binding;
                if (magics == null)
                    return Results.Json(AdminApiResponse.Ok("无可删除的技能"));

                int count = 0;
                var errors = new List<string>();

                foreach (var id in request.Ids)
                {
                    var magic = FindMagic(id);
                    if (magic == null)
                    {
                        errors.Add($"技能 #{id} 不存在");
                        continue;
                    }

                    magic.Delete();
                    count++;
                }

                LogService.Log($"[AdminAPI] 批量删除技能: 成功{count}个，失败{errors.Count}个");
                return Results.Json(AdminApiResponse<object>.Ok(new { deletedCount = count, errors }, $"成功删除 {count} 个技能"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"批量删除失败: {ex.Message}"));
            }
        }

        #endregion

        #region Maps

        /// <summary>
        /// 管理后台 - 地图列表
        /// </summary>
        private static IResult GetAdminMaps(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 50,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 50;

            var maps = SEnvir.MapInfoList?.Binding;
            if (maps == null)
                return Results.Json(AdminApiResponse<PagedResponse<AdminMapListDto>>.Ok(
                    new PagedResponse<AdminMapListDto> { Page = page, PageSize = pageSize }));

            var query = maps.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(m =>
                    m.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) == true ||
                    m.FileName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }

            var list = query.OrderBy(m => m.Index).ToList();
            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize);

            var result = paged.Select(m => new AdminMapListDto
            {
                Index = m.Index,
                FileName = m.FileName ?? "",
                MapName = m.Description ?? "",
                AllowRT = m.AllowRT,
                AllowTT = m.AllowTT,
                AllowRecall = m.AllowRecall,
                CanHorse = m.CanHorse,
                MinimumLevel = m.MinimumLevel,
                MaximumLevel = m.MaximumLevel
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<AdminMapListDto>>.Ok(
                new PagedResponse<AdminMapListDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 管理后台 - 地图详情
        /// </summary>
        private static IResult GetAdminMapDetail(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var map = FindMap(id);
            if (map == null)
                return Results.Json(AdminApiResponse<object>.Fail($"地图 #{id} 不存在"));

            return Results.Json(AdminApiResponse<object>.Ok(new AdminMapDetailDto
            {
                Index = map.Index,
                FileName = map.FileName ?? "",
                MapName = map.Description ?? "",
                AllowRT = map.AllowRT,
                AllowTT = map.AllowTT,
                AllowRecall = map.AllowRecall,
                CanHorse = map.CanHorse,
                CanMine = map.CanMine,
                CanMarriageRecall = map.CanMarriageRecall,
                MinimumLevel = map.MinimumLevel,
                MaximumLevel = map.MaximumLevel,
                MonsterHealth = map.MonsterHealth,
                MonsterDamage = map.MonsterDamage,
                DropRate = map.DropRate,
                ExperienceRate = map.ExperienceRate,
                GoldRate = map.GoldRate,
                Light = map.Light.ToString(),
                Fight = map.Fight.ToString()
            }));
        }

        /// <summary>
        /// 管理后台 - 更新地图
        /// </summary>
        private static IResult UpdateAdminMap(
            ClaimsPrincipal user,
            int id,
            UpdateAdminMapRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var map = FindMap(id);
            if (map == null)
                return Results.Json(AdminApiResponse<object>.Fail($"地图 #{id} 不存在"));

            try
            {
                if (request.MapName != null) map.Description = request.MapName;
                if (request.AllowRT.HasValue) map.AllowRT = request.AllowRT.Value;
                if (request.AllowTT.HasValue) map.AllowTT = request.AllowTT.Value;
                if (request.AllowRecall.HasValue) map.AllowRecall = request.AllowRecall.Value;
                if (request.CanHorse.HasValue) map.CanHorse = request.CanHorse.Value;
                if (request.CanMine.HasValue) map.CanMine = request.CanMine.Value;
                if (request.CanMarriageRecall.HasValue) map.CanMarriageRecall = request.CanMarriageRecall.Value;
                if (request.MinimumLevel.HasValue) map.MinimumLevel = request.MinimumLevel.Value;
                if (request.MaximumLevel.HasValue) map.MaximumLevel = request.MaximumLevel.Value;
                if (request.MonsterHealth.HasValue) map.MonsterHealth = request.MonsterHealth.Value;
                if (request.MonsterDamage.HasValue) map.MonsterDamage = request.MonsterDamage.Value;
                if (request.DropRate.HasValue) map.DropRate = request.DropRate.Value;
                if (request.ExperienceRate.HasValue) map.ExperienceRate = request.ExperienceRate.Value;
                if (request.GoldRate.HasValue) map.GoldRate = request.GoldRate.Value;

                LogService.Log($"[AdminAPI] 地图已更新: #{id} {map.Description}");
                return Results.Json(AdminApiResponse.Ok("地图更新成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"更新失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 创建地图
        /// </summary>
        private static IResult CreateMap(
            ClaimsPrincipal user,
            CreateAdminMapRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                if (string.IsNullOrWhiteSpace(request.FileName))
                    return Results.Json(AdminApiResponse<object>.Fail("地图文件名不能为空"));

                var map = SEnvir.MapInfoList.CreateNewObject();
                map.FileName = request.FileName;
                if (!string.IsNullOrWhiteSpace(request.MapName)) map.Description = request.MapName;

                LogService.Log($"[AdminAPI] 地图已创建: #{map.Index} {map.Description}");

                return Results.Json(AdminApiResponse<object>.Ok(new AdminMapListDto
                {
                    Index = map.Index,
                    FileName = map.FileName ?? "",
                    MapName = map.Description ?? "",
                    AllowRT = map.AllowRT,
                    AllowTT = map.AllowTT,
                    AllowRecall = map.AllowRecall,
                    CanHorse = map.CanHorse
                }, "地图创建成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"创建失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 删除地图
        /// </summary>
        private static IResult DeleteMap(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var map = FindMap(id);
                if (map == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"地图 #{id} 不存在"));

                var name = map.Description;
                map.Delete();

                LogService.Log($"[AdminAPI] 地图已删除: #{id} {name}");
                return Results.Json(AdminApiResponse.Ok("地图删除成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"删除失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 批量删除地图
        /// </summary>
        private static IResult BatchDeleteMaps(
            ClaimsPrincipal user,
            BatchDeleteAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Ids == null || request.Ids.Count == 0)
                return Results.Json(AdminApiResponse<object>.Fail("请提供要删除的ID列表"));

            try
            {
                var maps = SEnvir.MapInfoList?.Binding;
                if (maps == null)
                    return Results.Json(AdminApiResponse.Ok("无可删除的地图"));

                int count = 0;
                var errors = new List<string>();

                foreach (var id in request.Ids)
                {
                    var map = FindMap(id);
                    if (map == null)
                    {
                        errors.Add($"地图 #{id} 不存在");
                        continue;
                    }

                    map.Delete();
                    count++;
                }

                LogService.Log($"[AdminAPI] 批量删除地图: 成功{count}个，失败{errors.Count}个");
                return Results.Json(AdminApiResponse<object>.Ok(new { deletedCount = count, errors }, $"成功删除 {count} 个地图"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"批量删除失败: {ex.Message}"));
            }
        }

        #endregion

        #region NPCs

        /// <summary>
        /// 管理后台 - NPC列表
        /// </summary>
        private static IResult GetAdminNpcs(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 50,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 50;

            var npcs = SEnvir.NPCInfoList?.Binding;
            if (npcs == null)
                return Results.Json(AdminApiResponse<PagedResponse<AdminNpcListDto>>.Ok(
                    new PagedResponse<AdminNpcListDto> { Page = page, PageSize = pageSize }));

            var query = npcs.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(n =>
                    n.NPCName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true);
            }

            var list = query.OrderBy(n => n.Index).ToList();
            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize);

            var result = paged.Select(n => new AdminNpcListDto
            {
                Index = n.Index,
                Name = n.NPCName ?? "",
                Image = n.Image,
                MapName = n.Region?.Map?.Description ?? n.Region?.ServerDescription ?? "",
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<AdminNpcListDto>>.Ok(
                new PagedResponse<AdminNpcListDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 管理后台 - NPC详情
        /// </summary>
        private static IResult GetAdminNpcDetail(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Supervisor))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var npc = FindNpc(id);
            if (npc == null)
                return Results.Json(AdminApiResponse<object>.Fail($"NPC #{id} 不存在"));

            return Results.Json(AdminApiResponse<object>.Ok(new AdminNpcDetailDto
            {
                Index = npc.Index,
                Name = npc.NPCName ?? "",
                Image = npc.Image,
                MapName = npc.Region?.Map?.Description ?? npc.Region?.ServerDescription ?? ""
            }));
        }

        /// <summary>
        /// 管理后台 - 更新NPC
        /// </summary>
        private static IResult UpdateAdminNpc(
            ClaimsPrincipal user,
            int id,
            UpdateAdminNpcRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var npc = FindNpc(id);
            if (npc == null)
                return Results.Json(AdminApiResponse<object>.Fail($"NPC #{id} 不存在"));

            try
            {
                if (request.Name != null) npc.NPCName = request.Name;
                if (request.Image.HasValue) npc.Image = request.Image.Value;

                LogService.Log($"[AdminAPI] NPC已更新: #{id} {npc.NPCName}");
                return Results.Json(AdminApiResponse.Ok("NPC更新成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"更新失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 创建NPC
        /// </summary>
        private static IResult CreateNpc(
            ClaimsPrincipal user,
            CreateAdminNpcRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                if (string.IsNullOrWhiteSpace(request.Name))
                    return Results.Json(AdminApiResponse<object>.Fail("NPC名称不能为空"));

                var npc = SEnvir.NPCInfoList.CreateNewObject();
                npc.NPCName = request.Name;
                if (request.Image.HasValue) npc.Image = request.Image.Value;

                LogService.Log($"[AdminAPI] NPC已创建: #{npc.Index} {npc.NPCName}");

                return Results.Json(AdminApiResponse<object>.Ok(new AdminNpcListDto
                {
                    Index = npc.Index,
                    Name = npc.NPCName ?? "",
                    Image = npc.Image,
                    MapName = ""
                }, "NPC创建成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"创建失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 删除NPC
        /// </summary>
        private static IResult DeleteNpc(
            ClaimsPrincipal user,
            int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var npc = FindNpc(id);
                if (npc == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"NPC #{id} 不存在"));

                var name = npc.NPCName;
                npc.Delete();

                LogService.Log($"[AdminAPI] NPC已删除: #{id} {name}");
                return Results.Json(AdminApiResponse.Ok("NPC删除成功"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"删除失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 批量删除NPC
        /// </summary>
        private static IResult BatchDeleteNpcs(
            ClaimsPrincipal user,
            BatchDeleteAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Ids == null || request.Ids.Count == 0)
                return Results.Json(AdminApiResponse<object>.Fail("请提供要删除的ID列表"));

            try
            {
                var npcs = SEnvir.NPCInfoList?.Binding;
                if (npcs == null)
                    return Results.Json(AdminApiResponse.Ok("无可删除的NPC"));

                int count = 0;
                var errors = new List<string>();

                foreach (var id in request.Ids)
                {
                    var npc = FindNpc(id);
                    if (npc == null)
                    {
                        errors.Add($"NPC #{id} 不存在");
                        continue;
                    }

                    npc.Delete();
                    count++;
                }

                LogService.Log($"[AdminAPI] 批量删除NPC: 成功{count}个，失败{errors.Count}个");
                return Results.Json(AdminApiResponse<object>.Ok(new { deletedCount = count, errors }, $"成功删除 {count} 个NPC"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"批量删除失败: {ex.Message}"));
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

        private static MapInfo? FindMap(int id)
        {
            var maps = SEnvir.MapInfoList?.Binding;
            if (maps == null) return null;
            foreach (var map in maps)
            {
                if (map.Index == id) return map;
            }
            return null;
        }

        private static NPCInfo? FindNpc(int id)
        {
            var npcs = SEnvir.NPCInfoList?.Binding;
            if (npcs == null) return null;
            foreach (var npc in npcs)
            {
                if (npc.Index == id) return npc;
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
        [JsonPropertyName("class")] public string? Class { get; set; }
        [JsonPropertyName("school")] public string? School { get; set; }
        [JsonPropertyName("baseCost")] public int? BaseCost { get; set; }
        [JsonPropertyName("levelCost")] public int? LevelCost { get; set; }
        [JsonPropertyName("delay")] public int? Delay { get; set; }
        [JsonPropertyName("icon")] public int? Icon { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("needLevel1")] public int? NeedLevel1 { get; set; }
        [JsonPropertyName("needLevel2")] public int? NeedLevel2 { get; set; }
        [JsonPropertyName("needLevel3")] public int? NeedLevel3 { get; set; }
    }

    // ---- Batch Delete ----
    public class BatchDeleteAdminRequest
    {
        [JsonPropertyName("ids")] public List<int> Ids { get; set; } = new();
    }

    // ---- Maps ----
    public class AdminMapListDto
    {
        [JsonPropertyName("index")] public int Index { get; set; }
        [JsonPropertyName("fileName")] public string FileName { get; set; } = "";
        [JsonPropertyName("mapName")] public string MapName { get; set; } = "";
        [JsonPropertyName("allowRT")] public bool AllowRT { get; set; }
        [JsonPropertyName("allowTT")] public bool AllowTT { get; set; }
        [JsonPropertyName("allowRecall")] public bool AllowRecall { get; set; }
        [JsonPropertyName("canHorse")] public bool CanHorse { get; set; }
        [JsonPropertyName("minimumLevel")] public int MinimumLevel { get; set; }
        [JsonPropertyName("maximumLevel")] public int MaximumLevel { get; set; }
    }

    public class AdminMapDetailDto : AdminMapListDto
    {
        [JsonPropertyName("canMine")] public bool CanMine { get; set; }
        [JsonPropertyName("canMarriageRecall")] public bool CanMarriageRecall { get; set; }
        [JsonPropertyName("monsterHealth")] public int MonsterHealth { get; set; }
        [JsonPropertyName("monsterDamage")] public int MonsterDamage { get; set; }
        [JsonPropertyName("dropRate")] public int DropRate { get; set; }
        [JsonPropertyName("experienceRate")] public int ExperienceRate { get; set; }
        [JsonPropertyName("goldRate")] public int GoldRate { get; set; }
        [JsonPropertyName("light")] public string Light { get; set; } = "";
        [JsonPropertyName("fight")] public string Fight { get; set; } = "";
    }

    public class CreateAdminMapRequest
    {
        [JsonPropertyName("fileName")] public string FileName { get; set; } = "";
        [JsonPropertyName("mapName")] public string? MapName { get; set; }
    }

    public class UpdateAdminMapRequest
    {
        [JsonPropertyName("mapName")] public string? MapName { get; set; }
        [JsonPropertyName("allowRT")] public bool? AllowRT { get; set; }
        [JsonPropertyName("allowTT")] public bool? AllowTT { get; set; }
        [JsonPropertyName("allowRecall")] public bool? AllowRecall { get; set; }
        [JsonPropertyName("canHorse")] public bool? CanHorse { get; set; }
        [JsonPropertyName("canMine")] public bool? CanMine { get; set; }
        [JsonPropertyName("canMarriageRecall")] public bool? CanMarriageRecall { get; set; }
        [JsonPropertyName("minimumLevel")] public int? MinimumLevel { get; set; }
        [JsonPropertyName("maximumLevel")] public int? MaximumLevel { get; set; }
        [JsonPropertyName("monsterHealth")] public int? MonsterHealth { get; set; }
        [JsonPropertyName("monsterDamage")] public int? MonsterDamage { get; set; }
        [JsonPropertyName("dropRate")] public int? DropRate { get; set; }
        [JsonPropertyName("experienceRate")] public int? ExperienceRate { get; set; }
        [JsonPropertyName("goldRate")] public int? GoldRate { get; set; }
    }

    // ---- NPCs ----
    public class AdminNpcListDto
    {
        [JsonPropertyName("index")] public int Index { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("image")] public int Image { get; set; }
        [JsonPropertyName("mapName")] public string MapName { get; set; } = "";
    }

    public class AdminNpcDetailDto : AdminNpcListDto
    {
    }

    public class CreateAdminNpcRequest
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("image")] public int? Image { get; set; }
    }

    public class UpdateAdminNpcRequest
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("image")] public int? Image { get; set; }
    }

    #endregion
}
