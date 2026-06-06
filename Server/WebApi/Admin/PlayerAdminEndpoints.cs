using System.Security.Claims;
using System.Text.Json.Serialization;
using Library;
using Server.DBModels;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;
using Zircon.Server.Models;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 管理后台玩家管理端点
    /// </summary>
    public static class PlayerAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/players")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            // 在线玩家列表
            group.MapGet("/online", GetOnlinePlayers);

            // 所有玩家分页搜索
            group.MapGet("/", GetAllPlayers);

            // 踢下线
            group.MapPost("/{name}/kick", KickPlayer);

            // 封禁玩家
            group.MapPost("/{name}/ban", BanPlayer);

            // 解封玩家
            group.MapPost("/{name}/unban", UnbanPlayer);

            // 发物品
            group.MapPost("/{name}/giveitem", GiveItem);
        }

        /// <summary>
        /// 获取在线玩家列表
        /// </summary>
        private static IResult GetOnlinePlayers(ClaimsPrincipal user)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var players = SEnvir.Players;
            if (players == null || players.Count == 0)
                return Results.Json(AdminApiResponse<object>.Ok(new { total = 0, players = Array.Empty<object>() }));

            var list = players.Select(p => new
            {
                name = p.Character?.CharacterName ?? p.Name ?? "未知",
                level = p.Level,
                @class = p.Class.ToString(),
                map = p.CurrentMap?.Info?.Description ?? "未知",
                ip = p.Connection?.IPAddress ?? ""
            }).ToList();

            return Results.Json(AdminApiResponse<object>.Ok(new { total = list.Count, players = list }));
        }

        /// <summary>
        /// 获取所有玩家（分页搜索）
        /// </summary>
        private static IResult GetAllPlayers(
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
                return Results.Json(AdminApiResponse<PagedResponse<PlayerListDto>>.Ok(
                    new PagedResponse<PlayerListDto> { Page = page, PageSize = pageSize }));

            var query = new List<CharacterInfo>();
            for (int i = 0; i < characters.Count; i++)
            {
                var c = characters[i];
                if (c.Deleted) continue;

                if (string.IsNullOrEmpty(search) ||
                    c.CharacterName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true ||
                    c.Account?.EMailAddress?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
                {
                    query.Add(c);
                }
            }

            var total = query.Count;
            var paged = query
                .OrderByDescending(c => c.LastLogin)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c =>
                {
                    // 检查是否在线
                    var isOnline = SEnvir.Players?.Any(p =>
                        string.Equals(p.Character?.CharacterName, c.CharacterName, StringComparison.OrdinalIgnoreCase)) == true;

                    return new PlayerListDto
                    {
                        Name = c.CharacterName ?? "",
                        AccountEmail = c.Account?.EMailAddress ?? "",
                        Level = c.Level,
                        Class = c.Class.ToString(),
                        Gender = c.Gender.ToString(),
                        IsOnline = isOnline,
                        IsBanned = c.Account?.Banned ?? false,
                        LastLogin = c.LastLogin
                    };
                })
                .ToList();

            return Results.Json(AdminApiResponse<PagedResponse<PlayerListDto>>.Ok(
                new PagedResponse<PlayerListDto>
                {
                    Items = paged,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 踢玩家下线
        /// </summary>
        private static IResult KickPlayer(
            ClaimsPrincipal user,
            string name)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));

            if (player?.Connection == null)
                return Results.Json(AdminApiResponse.Fail($"玩家 '{name}' 不在线或不存在"));

            player.Connection.TryDisconnect();
            LogService.Log($"[AdminAPI] 玩家 {name} 被管理员踢下线");
            return Results.Json(AdminApiResponse.Ok($"玩家 '{name}' 已被踢下线"));
        }

        /// <summary>
        /// 封禁玩家（按角色名封禁对应账号）
        /// </summary>
        private static IResult BanPlayer(
            ClaimsPrincipal user,
            string name,
            BanPlayerRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            var account = character.Account;
            if (account == null)
                return Results.Json(AdminApiResponse.Fail("该角色没有关联账号"));

            // 不能封禁比自己权限高的账号
            if (account.Identify >= JwtHelper.GetIdentity(user))
                return Results.Json(AdminApiResponse.Fail("无法封禁权限不低于自己的账号"));

            account.Banned = true;
            if (request.Duration > 0)
                account.ExpiryDate = DateTime.UtcNow.AddSeconds(request.Duration);
            else
                account.ExpiryDate = DateTime.MaxValue;
            account.BanReason = $"管理员 {JwtHelper.GetEmail(user)} 封禁";

            // 如果该玩家在线，强制踢下线
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));
            player?.Connection?.TryDisconnect();

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 玩家 {name} 的账号已被封禁 (时长: {request.Duration}秒)");
            return Results.Json(AdminApiResponse.Ok($"玩家 '{name}' 已被封禁"));
        }

        /// <summary>
        /// 解封玩家
        /// </summary>
        private static IResult UnbanPlayer(
            ClaimsPrincipal user,
            string name)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var character = SEnvir.GetCharacter(name);
            if (character == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不存在"));

            var account = character.Account;
            if (account == null)
                return Results.Json(AdminApiResponse.Fail("该角色没有关联账号"));

            account.Banned = false;
            account.ExpiryDate = DateTime.MinValue;
            account.BanReason = null;

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 玩家 {name} 的账号已解封");
            return Results.Json(AdminApiResponse.Ok($"玩家 '{name}' 已解封"));
        }

        /// <summary>
        /// 给在线玩家发放物品
        /// </summary>
        private static IResult GiveItem(
            ClaimsPrincipal user,
            string name,
            GiveItemAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (string.IsNullOrWhiteSpace(request.ItemName))
                return Results.Json(AdminApiResponse.Fail("物品名称不能为空"));

            if (request.Count < 1)
                request.Count = 1;

            // 查找物品定义
            var itemInfo = SEnvir.GetItemInfo(request.ItemName);
            if (itemInfo == null)
                return Results.Json(AdminApiResponse.Fail($"物品 '{request.ItemName}' 不存在"));

            // 查找在线玩家
            var player = SEnvir.Players?.FirstOrDefault(p =>
                string.Equals(p.Character?.CharacterName, name, StringComparison.OrdinalIgnoreCase));

            if (player == null)
                return Results.Json(AdminApiResponse.Fail($"角色 '{name}' 不在线，请确保角色在线后再发放物品"));

            // 创建物品并发放
            int giveCount = Math.Min(request.Count, itemInfo.StackSize > 0 ? itemInfo.StackSize : int.MaxValue);
            var itemCheck = new ItemCheck(itemInfo, giveCount, UserItemFlags.None, TimeSpan.Zero);
            if (!player.CanGainItems(false, itemCheck))
                return Results.Json(AdminApiResponse.Fail("角色背包已满"));

            var userItem = SEnvir.CreateFreshItem(itemInfo);
            if (userItem == null)
                return Results.Json(AdminApiResponse.Fail("创建物品失败"));

            userItem.Count = giveCount;
            player.GainItem(userItem);

            LogService.Log($"[AdminAPI] 已给予玩家 {name} {giveCount} 个 {itemInfo.ItemName}");
            return Results.Json(AdminApiResponse.Ok($"已给予玩家 '{name}' {giveCount} 个 {itemInfo.ItemName}"));
        }
    }

    #region DTOs

    /// <summary>
    /// 玩家列表 DTO
    /// </summary>
    public class PlayerListDto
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

        [JsonPropertyName("isOnline")]
        public bool IsOnline { get; set; }

        [JsonPropertyName("isBanned")]
        public bool IsBanned { get; set; }

        [JsonPropertyName("lastLogin")]
        public DateTime LastLogin { get; set; }
    }

    /// <summary>
    /// 封禁玩家请求
    /// </summary>
    public class BanPlayerRequest
    {
        [JsonPropertyName("duration")]
        public int Duration { get; set; }
    }

    /// <summary>
    /// 发放物品请求
    /// </summary>
    public class GiveItemAdminRequest
    {
        [JsonPropertyName("itemName")]
        public string ItemName { get; set; } = "";

        [JsonPropertyName("count")]
        public int Count { get; set; } = 1;
    }

    #endregion
}
