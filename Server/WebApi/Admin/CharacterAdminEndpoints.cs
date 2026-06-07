using System.Drawing;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Library;
using Library.Network.ServerPackets;
using S = Library.Network.ServerPackets;
using Library.SystemModels;
using Server.DBModels;
using Server.Envir;
using Server.WebApi.Auth;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 管理后台角色管理端点
    /// </summary>
    public static class CharacterAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/characters")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            // 角色列表（分页搜索）
            group.MapGet("/", GetCharacters);

            // 角色详情（等级/装备/技能/背包/金币）
            group.MapGet("/{name}", GetCharacterDetail);

            // 修改等级
            group.MapPost("/{name}/level", SetLevel);

            // 修改技能等级
            group.MapPost("/{name}/skills", SetSkillLevel);

            // 修改修炼属性
            group.MapPost("/{name}/stats", SetStats);

            // 修改装备属性
            group.MapPost("/{name}/equipment", UpdateEquipment);

            // 删除角色
            group.MapDelete("/{name}", DeleteCharacter);

            // 传送角色
            group.MapPost("/{name}/teleport", TeleportCharacter);
        }

        /// <summary>
        /// 获取角色列表（分页搜索）
        /// </summary>
        private static IResult GetCharacters(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 20,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 100) pageSize = 20;

            var characters = SEnvir.CharacterInfoList;
            if (characters == null)
                return Results.Json(AdminApiResponse<PagedResponse<CharacterAdminListDto>>.Ok(
                    new PagedResponse<CharacterAdminListDto> { Page = page, PageSize = pageSize }));

            var query = new List<CharacterInfo>();
            for (int i = 0; i < characters.Count; i++)
            {
                var c = characters[i];
                if (c.Deleted) continue;

                if (string.IsNullOrEmpty(search) ||
                    c.CharacterName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
                {
                    query.Add(c);
                }
            }

            var total = query.Count;
            var paged = query
                .OrderByDescending(c => c.Level)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new CharacterAdminListDto
                {
                    Name = c.CharacterName ?? "",
                    AccountEmail = c.Account?.EMailAddress ?? "",
                    Level = c.Level,
                    Class = c.Class.ToString(),
                    Gender = c.Gender.ToString(),
                    LastLogin = c.LastLogin,
                    Deleted = c.Deleted
                })
                .ToList();

            return Results.Json(AdminApiResponse<PagedResponse<CharacterAdminListDto>>.Ok(
                new PagedResponse<CharacterAdminListDto>
                {
                    Items = paged,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 获取角色详情（含装备、技能、背包、金币）
        /// </summary>
        private static IResult GetCharacterDetail(
            ClaimsPrincipal user,
            string name)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse<object>.Fail($"角色 '{name}' 不存在"));

            // 检查是否在线
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            bool isOnline = player != null;

            // 装备列表
            var equipment = new List<CharacterItemDto>();
            // 背包列表
            var inventory = new List<CharacterItemDto>();

            if (character.Items != null)
            {
                foreach (var item in character.Items)
                {
                    var dto = new CharacterItemDto
                    {
                        Slot = item.Slot,
                        ItemIndex = item.Info?.Index ?? 0,
                        ItemName = item.Info?.ItemName ?? "未知物品",
                        Count = (int)item.Count,
                        Durability = item.CurrentDurability,
                        MaxDurability = item.MaxDurability,
                        Flags = item.Flags.ToString()
                    };

                    // 附加属性列表
                    if (item.AddedStats != null && item.AddedStats.Count > 0)
                    {
                        var itemStats = new List<StatItemDto>();
                        foreach (var s in item.AddedStats)
                        {
                            if (s.StatSource == StatSource.Added)
                            {
                                itemStats.Add(new StatItemDto { StatName = s.Stat.ToString(), Value = s.Amount });
                            }
                        }
                        if (itemStats.Count > 0)
                        {
                            dto.Stats = itemStats;
                        }
                    }

                    // 装备槽位 >= EquipmentOffSet(1000)，背包槽位 < 1000
                    if (item.Slot >= Globals.EquipmentOffSet)
                        equipment.Add(dto);
                    else
                        inventory.Add(dto);
                }
            }

            // 技能列表
            var skills = new List<CharacterSkillDto>();
            if (character.Magics != null)
            {
                foreach (var magic in character.Magics)
                {
                    skills.Add(new CharacterSkillDto
                    {
                        Index = magic.Info?.Index ?? 0,
                        Name = magic.Info?.Name ?? "未知技能",
                        Level = magic.Level,
                        Icon = magic.Info?.Icon ?? 0,
                        Set1Key = magic.Set1Key.ToString(),
                        Set2Key = magic.Set2Key.ToString()
                    });
                }
            }

            // 修炼属性（Stats）
            var stats = new List<StatItemDto>();
            if (player != null)
            {
                // 在线角色使用实时计算属性
                foreach (Stat stat in Enum.GetValues(typeof(Stat)))
                    stats.Add(new StatItemDto { StatName = stat.ToString(), Value = player.Stats[stat] });
            }
            else if (character.LastStats != null)
            {
                // 离线角色使用数据库缓存的属性
                foreach (var pair in character.LastStats.Values)
                    stats.Add(new StatItemDto { StatName = pair.Key.ToString(), Value = pair.Value });
            }

            // 修炼数据 (HermitStats)
            var hermitStats = new List<StatItemDto>();
            if (character.HermitStats != null)
            {
                foreach (var pair in character.HermitStats.Values)
                    hermitStats.Add(new StatItemDto { StatName = pair.Key.ToString(), Value = pair.Value });
            }
            var trainingData = new TrainingDataDto
            {
                RemainingPoints = Math.Max(0, character.Level - 39 - character.SpentPoints),
                TotalPoints = Math.Max(0, character.Level - 39),
                SpentPoints = character.SpentPoints,
                HermitStats = hermitStats
            };

            // 在线额外信息
            var detail = new CharacterDetailDto
            {
                Name = character.CharacterName ?? "",
                AccountEmail = character.Account?.EMailAddress ?? "",
                Level = character.Level,
                Class = character.Class.ToString(),
                Gender = character.Gender.ToString(),
                Experience = (long)character.Experience,
                Gold = character.Account?.Gold ?? 0,
                GameGold = character.Account?.GameGold ?? 0,
                LastLogin = character.LastLogin,
                IsOnline = isOnline,
                CurrentMap = isOnline ? player?.CurrentMap?.Info?.Description : character.CurrentMap?.Description,
                CurrentX = isOnline ? player?.CurrentLocation.X : 0,
                CurrentY = isOnline ? player?.CurrentLocation.Y : 0,
                HP = isOnline ? (player?.CurrentHP ?? 0) : 0,
                MP = isOnline ? (player?.CurrentMP ?? 0) : 0,
                Equipment = equipment,
                Inventory = inventory,
                Skills = skills,
                Stats = stats,
                TrainingPoints = character.Level * 3,
                TrainingData = trainingData
            };

            return Results.Json(AdminApiResponse<CharacterDetailDto>.Ok(detail));
        }

        /// <summary>
        /// 修改角色等级
        /// </summary>
        private static IResult SetLevel(
            ClaimsPrincipal user,
            string name,
            SetLevelAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (request.Level < 1 || request.Level > 500)
                return Results.Json(AdminApiResponse.Fail("等级必须在 1-500 之间"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            character.Level = request.Level;

            // 如果角色在线，同步更新 PlayerObject 的等级
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (player != null)
            {
                player.Level = request.Level;
                player.RefreshStats();
                // 实时同步到客户端
                player.Broadcast(new S.ObjectLeveled { ObjectID = player.ObjectID, Level = request.Level });
                player.Enqueue(new S.LevelChanged { Level = request.Level, Experience = (long)character.Experience });
                player.LevelUp();
            }

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 角色 {name} 等级已设置为 {request.Level}");
            return Results.Json(AdminApiResponse.Ok($"角色 '{name}' 等级已设置为 {request.Level}"));
        }

        /// <summary>
        /// 修改技能等级
        /// </summary>
        private static IResult SetSkillLevel(
            ClaimsPrincipal user,
            string name,
            SetSkillLevelAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            // 查找技能
            UserMagic? magic = null;
            if (character.Magics != null)
            {
                foreach (var m in character.Magics)
                {
                    if (m.Info?.Index == request.SkillIndex)
                    {
                        magic = m;
                        break;
                    }
                }
            }

            if (magic == null)
                return Results.Json(AdminApiResponse.Fail($"技能索引 {request.SkillIndex} 不存在于角色 '{name}'"));

            if (request.Level < 0 || request.Level > 7)
                return Results.Json(AdminApiResponse.Fail("技能等级必须在 0-6 之间"));

            // 如果角色在线，同步更新 PlayerObject 的技能等级
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (player != null && magic.Info != null)
            {
                if (player.Magics.TryGetValue(magic.Info.Magic, out var pm))
                {
                    pm.Level = request.Level;
                    // 实时同步到客户端
                    player.Enqueue(new S.MagicLeveled { InfoIndex = magic.Info.Index, Level = request.Level });
                }
            }

            magic.Level = request.Level;
            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 角色 {name} 技能 {magic.Info?.Name} 等级已设置为 {request.Level}");
            return Results.Json(AdminApiResponse.Ok($"技能 '{magic.Info?.Name ?? "未知"}' 等级已设置为 {request.Level}"));
        }

        /// <summary>
        /// 修改角色修炼属性
        /// </summary>
        private static IResult SetStats(
            ClaimsPrincipal user,
            string name,
            SetStatsAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            // 应用修炼属性到角色
            if (request.Stats != null)
            {
                foreach (var stat in request.Stats)
                {
                    if (Enum.TryParse<Stat>(stat.StatName, out var statEnum))
                    {
                        character.LastStats[statEnum] = stat.Value;

                        // 同时更新 HermitStats（如果该属性可修炼）
                        if (IsHermitTrainableStat(statEnum))
                            character.HermitStats[statEnum] = stat.Value;
                    }
                }
            }

            // 同步 SpentPoints（根据 HermitStats 总点数重新计算）
            int totalHermitPoints = 0;
            if (character.HermitStats != null)
            {
                foreach (var pair in character.HermitStats.Values)
                    totalHermitPoints += Math.Abs(pair.Value);
            }
            character.SpentPoints = totalHermitPoints;

            // 如果角色在线，同步更新 PlayerObject 的属性
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (player != null)
            {
                foreach (var stat in request.Stats ?? new())
                {
                    if (Enum.TryParse<Stat>(stat.StatName, out var statEnum))
                    {
                        player.Stats[statEnum] = stat.Value;
                    }
                }
                player.RefreshStats();
            }

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 角色 {name} 修炼属性已更新");
            return Results.Json(AdminApiResponse.Ok($"角色 '{name}' 修炼属性已更新"));
        }

        /// <summary>
        /// 修改装备属性（持久度等）
        /// </summary>
        private static IResult UpdateEquipment(
            ClaimsPrincipal user,
            string name,
            UpdateEquipmentAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            // 通过槽位查找物品
            UserItem? item = null;
            if (character.Items != null)
            {
                foreach (var i in character.Items)
                {
                    if (i.Slot == request.Slot)
                    {
                        item = i;
                        break;
                    }
                }
            }

            if (item == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 未找到槽位 {request.Slot} 中的装备"));

            // 更新持久度
            if (request.CurrentDurability.HasValue)
                item.CurrentDurability = Math.Max(0, Math.Min(request.CurrentDurability.Value, item.MaxDurability));

            if (request.MaxDurability.HasValue)
                item.MaxDurability = Math.Max(0, request.MaxDurability.Value);

            // 更新附加属性
            bool statsChanged = false;
            if (request.Stats != null)
            {
                // 删除所有 StatSource.Added 的现有属性
                for (int i = item.AddedStats.Count - 1; i >= 0; i--)
                {
                    if (item.AddedStats[i].StatSource == StatSource.Added)
                    {
                        item.AddedStats[i].Delete();
                    }
                }

                // 添加请求中的新属性（跳过值为 0 的条目）
                foreach (var statDto in request.Stats)
                {
                    if (statDto.Value == 0) continue;

                    if (Enum.TryParse<Stat>(statDto.StatName, out var statEnum))
                    {
                        var newStat = SEnvir.UserItemStatsList.CreateNewObject();
                        newStat.Item = item;
                        newStat.Stat = statEnum;
                        newStat.Amount = statDto.Value;
                        newStat.StatSource = StatSource.Added;
                    }
                }

                item.StatsChanged();
                statsChanged = true;
            }

            // 如果角色在线，同步更新 PlayerObject 并发送网络包
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (player != null)
            {
                int equipIndex = request.Slot - Globals.EquipmentOffSet;
                if (equipIndex >= 0 && equipIndex < player.Equipment.Length && player.Equipment[equipIndex] == item)
                {
                    if (request.CurrentDurability.HasValue)
                    {
                        player.Connection?.Enqueue(new ItemDurability
                        {
                            GridType = GridType.Equipment,
                            Slot = equipIndex,
                            CurrentDurability = item.CurrentDurability
                        });
                    }

                    if (statsChanged)
                    {
                        player.Connection?.Enqueue(new ItemStatsRefreshed
                        {
                            GridType = GridType.Equipment,
                            Slot = equipIndex,
                            NewStats = new Stats(item.Stats)
                        });
                    }
                }

                if (statsChanged)
                {
                    player.RefreshStats();
                }

                // 提示玩家装备已修改
                player.Connection?.ReceiveChat("管理员已修改你的装备属性", MessageType.System);
            }

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 角色 {name} 装备槽位 {request.Slot} 已更新");
            return Results.Json(AdminApiResponse.Ok($"装备 '{item.Info?.ItemName ?? "未知"}' 属性已更新"));
        }

        /// <summary>
        /// 传送角色到指定地图
        /// </summary>
        private static IResult TeleportCharacter(
            ClaimsPrincipal user,
            string name,
            TeleportAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (string.IsNullOrWhiteSpace(request.MapName))
                return Results.Json(AdminApiResponse.Fail("地图名称不能为空"));

            // 查找在线玩家
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));

            if (player == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不在线"));

            // 按地图名查找地图（支持模糊匹配）
            Library.SystemModels.MapInfo? mapInfo = null;
            var maps = SEnvir.MapInfoList;
            if (maps != null)
            {
                for (int i = 0; i < maps.Count; i++)
                {
                    if (maps[i].Description?.Contains(request.MapName, StringComparison.OrdinalIgnoreCase) == true ||
                        string.Equals(maps[i].FileName, request.MapName, StringComparison.OrdinalIgnoreCase))
                    {
                        mapInfo = maps[i];
                        break;
                    }
                }
            }

            if (mapInfo == null)
                return Results.Json(AdminApiResponse.Fail($"地图 '{request.MapName}' 不存在"));

            var map = SEnvir.GetMap(mapInfo);
            if (map == null)
                return Results.Json(AdminApiResponse.Fail("地图实例不存在"));

            // 确定传送坐标
            Point location;
            if (request.X.HasValue && request.Y.HasValue)
            {
                location = new Point(request.X.Value, request.Y.Value);
            }
            else
            {
                location = map.GetRandomLocation();
            }

            var result = player.Teleport(map, location);
            if (!string.IsNullOrEmpty(result))
                return Results.Json(AdminApiResponse.Fail($"传送失败: {result}"));

            LogService.Log($"[AdminAPI] 角色 {name} 已传送到 {mapInfo.Description} ({location.X},{location.Y})");
            return Results.Json(AdminApiResponse.Ok($"角色 '{name}' 已传送到 {mapInfo.Description}"));
        }

        /// <summary>
        /// 删除角色
        /// </summary>
        private static IResult DeleteCharacter(ClaimsPrincipal user, string name)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var characters = SEnvir.CharacterInfoList;
            var character = characters?.Binding.FirstOrDefault(c =>
                string.Equals(c.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            // 如果角色在线，踢下线
            var player = SEnvir.Players.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            if (player != null)
                player.Connection?.TryDisconnect();

            character.Deleted = true;
            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 角色 {name} 已被删除");
            return Results.Json(AdminApiResponse.Ok($"角色 '{name}' 已删除"));
        }

        /// <summary>
        /// 判断是否为可修炼属性
        /// </summary>
        private static readonly HashSet<Stat> HermitTrainableStats = new()
        {
            Stat.MaxAC, Stat.MaxMR,
            Stat.MaxDC, Stat.MaxMC, Stat.MaxSC,
            Stat.Health, Stat.Mana,
            Stat.FireAttack, Stat.IceAttack, Stat.LightningAttack, Stat.WindAttack,
            Stat.HolyAttack, Stat.DarkAttack, Stat.PhantomAttack
        };

        private static bool IsHermitTrainableStat(Stat stat) => HermitTrainableStats.Contains(stat);
    }

    #region DTOs

    /// <summary>
    /// 角色列表 DTO
    /// </summary>
    public class CharacterAdminListDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("accountEmail")]
        public string AccountEmail { get; set; } = "";

        [JsonPropertyName("level")]
        public int Level { get; set; }

        [JsonPropertyName("class")]
        public string Class { get; set; } = "";

        [JsonPropertyName("gender")]
        public string Gender { get; set; } = "";

        [JsonPropertyName("lastLogin")]
        public DateTime LastLogin { get; set; }

        [JsonPropertyName("deleted")]
        public bool Deleted { get; set; }
    }

    /// <summary>
    /// 角色详情 DTO（含装备/技能/背包/金币）
    /// </summary>
    public class CharacterDetailDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("accountEmail")]
        public string AccountEmail { get; set; } = "";

        [JsonPropertyName("level")]
        public int Level { get; set; }

        [JsonPropertyName("class")]
        public string Class { get; set; } = "";

        [JsonPropertyName("gender")]
        public string Gender { get; set; } = "";

        [JsonPropertyName("experience")]
        public long Experience { get; set; }

        [JsonPropertyName("gold")]
        public long Gold { get; set; }

        [JsonPropertyName("gameGold")]
        public int GameGold { get; set; }

        [JsonPropertyName("trainingPoints")]
        public int TrainingPoints { get; set; }

        [JsonPropertyName("lastLogin")]
        public DateTime LastLogin { get; set; }

        [JsonPropertyName("isOnline")]
        public bool IsOnline { get; set; }

        [JsonPropertyName("currentMap")]
        public string? CurrentMap { get; set; }

        [JsonPropertyName("currentX")]
        public int? CurrentX { get; set; }

        [JsonPropertyName("currentY")]
        public int? CurrentY { get; set; }

        [JsonPropertyName("hp")]
        public int HP { get; set; }

        [JsonPropertyName("mp")]
        public int MP { get; set; }

        [JsonPropertyName("equipment")]
        public List<CharacterItemDto> Equipment { get; set; } = new();

        [JsonPropertyName("inventory")]
        public List<CharacterItemDto> Inventory { get; set; } = new();

        [JsonPropertyName("skills")]
        public List<CharacterSkillDto> Skills { get; set; } = new();

        [JsonPropertyName("stats")]
        public List<StatItemDto> Stats { get; set; } = new();

        [JsonPropertyName("trainingData")]
        public TrainingDataDto? TrainingData { get; set; }
    }

    /// <summary>
    /// 角色物品 DTO
    /// </summary>
    public class CharacterItemDto
    {
        [JsonPropertyName("slot")]
        public int Slot { get; set; }

        [JsonPropertyName("itemIndex")]
        public int ItemIndex { get; set; }

        [JsonPropertyName("itemName")]
        public string ItemName { get; set; } = "";

        [JsonPropertyName("count")]
        public int Count { get; set; }

        [JsonPropertyName("durability")]
        public int Durability { get; set; }

        [JsonPropertyName("maxDurability")]
        public int MaxDurability { get; set; }

        [JsonPropertyName("flags")]
        public string Flags { get; set; } = "";

        [JsonPropertyName("stats")]
        public List<StatItemDto>? Stats { get; set; }
    }

    /// <summary>
    /// 角色技能 DTO
    /// </summary>
    public class CharacterSkillDto
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("level")]
        public int Level { get; set; }

        [JsonPropertyName("icon")]
        public int Icon { get; set; }

        [JsonPropertyName("set1Key")]
        public string Set1Key { get; set; } = "";

        [JsonPropertyName("set2Key")]
        public string Set2Key { get; set; } = "";
    }

    /// <summary>
    /// 修炼属性 DTO
    /// </summary>
    public class StatItemDto
    {
        [JsonPropertyName("statName")]
        public string StatName { get; set; } = "";

        [JsonPropertyName("value")]
        public int Value { get; set; }
    }

    /// <summary>
    /// 修改等级请求
    /// </summary>
    public class SetLevelAdminRequest
    {
        [JsonPropertyName("level")]
        public int Level { get; set; }
    }

    /// <summary>
    /// 修改技能等级请求
    /// </summary>
    public class SetSkillLevelAdminRequest
    {
        [JsonPropertyName("skillIndex")]
        public int SkillIndex { get; set; }

        [JsonPropertyName("level")]
        public int Level { get; set; }
    }

    /// <summary>
    /// 修改修炼属性请求
    /// </summary>
    public class SetStatsAdminRequest
    {
        [JsonPropertyName("stats")]
        public List<StatValueDto> Stats { get; set; } = new();
    }

    /// <summary>
    /// 修炼属性值 DTO
    /// </summary>
    public class StatValueDto
    {
        [JsonPropertyName("statName")]
        public string StatName { get; set; } = "";

        [JsonPropertyName("value")]
        public int Value { get; set; }
    }

    /// <summary>
    /// 传送请求
    /// </summary>
    public class TeleportAdminRequest
    {
        [JsonPropertyName("mapName")]
        public string MapName { get; set; } = "";

        [JsonPropertyName("x")]
        public int? X { get; set; }

        [JsonPropertyName("y")]
        public int? Y { get; set; }
    }

    /// <summary>
    /// 修炼数据 DTO
    /// </summary>
    public class TrainingDataDto
    {
        [JsonPropertyName("remainingPoints")]
        public int RemainingPoints { get; set; }

        [JsonPropertyName("totalPoints")]
        public int TotalPoints { get; set; }

        [JsonPropertyName("spentPoints")]
        public int SpentPoints { get; set; }

        [JsonPropertyName("hermitStats")]
        public List<StatItemDto> HermitStats { get; set; } = new();
    }

    /// <summary>
    /// 修改装备属性请求
    /// </summary>
    public class UpdateEquipmentAdminRequest
    {
        [JsonPropertyName("slot")]
        public int Slot { get; set; }

        [JsonPropertyName("currentDurability")]
        public int? CurrentDurability { get; set; }

        [JsonPropertyName("maxDurability")]
        public int? MaxDurability { get; set; }

        [JsonPropertyName("stats")]
        public List<StatValueDto>? Stats { get; set; }
    }

    #endregion
}
