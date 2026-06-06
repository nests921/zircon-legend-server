using System.Security.Claims;
using System.Text.Json.Serialization;
using Library;
using Server.DBModels;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 管理后台账号管理端点
    /// </summary>
    public static class AccountAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/accounts")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            // 账号列表（分页搜索）
            group.MapGet("/", GetAccounts);

            // 封禁账号
            group.MapPost("/{email}/ban", BanAccount);

            // 解封账号
            group.MapPost("/{email}/unban", UnbanAccount);

            // 重置密码
            group.MapPost("/{email}/reset-password", ResetPassword);

            // 调整身份
            group.MapPut("/{email}/identity", UpdateIdentity);

            // 删除账号
            group.MapDelete("/{email}", DeleteAccount);
        }

        /// <summary>
        /// 获取账号列表（分页搜索）
        /// </summary>
        private static IResult GetAccounts(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 20,
            string? search = null)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 100) pageSize = 20;

            var accounts = SEnvir.AccountInfoList;
            if (accounts == null)
                return Results.Json(AdminApiResponse<PagedResponse<AccountAdminDto>>.Ok(
                    new PagedResponse<AccountAdminDto> { Page = page, PageSize = pageSize }));

            var query = new List<AccountInfo>();
            for (int i = 0; i < accounts.Count; i++)
            {
                var a = accounts[i];
                if (string.IsNullOrEmpty(search) ||
                    a.EMailAddress?.Contains(search, StringComparison.OrdinalIgnoreCase) == true ||
                    a.LastIP?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
                {
                    query.Add(a);
                }
            }

            var total = query.Count;
            var paged = query
                .OrderByDescending(a => a.CreationDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(a => new AccountAdminDto
                {
                    Email = a.EMailAddress ?? "",
                    Identity = a.Identify.ToString(),
                    Banned = a.Banned,
                    BanReason = a.BanReason,
                    CreationDate = a.CreationDate,
                    LastLogin = a.LastLogin,
                    LastIP = a.LastIP ?? "",
                    CharacterCount = a.Characters?.Count(c => !c.Deleted) ?? 0,
                    Gold = a.Gold,
                    GameGold = a.GameGold,
                    Observer = a.Observer
                })
                .ToList();

            return Results.Json(AdminApiResponse<PagedResponse<AccountAdminDto>>.Ok(
                new PagedResponse<AccountAdminDto>
                {
                    Items = paged,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 封禁账号
        /// </summary>
        private static IResult BanAccount(
            ClaimsPrincipal user,
            string email,
            BanAccountRequest? request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var account = FindAccountByEmail(email);
            if (account == null)
                return Results.Json(AdminApiResponse.Fail($"账号 '{email}' 不存在"));

            // 不能封禁比自己权限高的账号
            if (account.Identify >= JwtHelper.GetIdentity(user))
                return Results.Json(AdminApiResponse.Fail("无法封禁权限不低于自己的账号"));

            account.Banned = true;
            account.BanReason = request?.Reason ?? $"管理员 {JwtHelper.GetEmail(user)} 封禁";
            account.ExpiryDate = DateTime.MaxValue;

            // 如果该账号有玩家在线，强制踢下线
            for (int i = 0; i < SEnvir.Players.Count; i++)
            {
                var p = SEnvir.Players[i];
                if (string.Equals(p.Character?.Account?.EMailAddress, email, StringComparison.OrdinalIgnoreCase))
                {
                    p.Connection?.TryDisconnect();
                    break;
                }
            }

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 账号 {email} 已被封禁");
            return Results.Json(AdminApiResponse.Ok($"账号 '{email}' 已被封禁"));
        }

        /// <summary>
        /// 解封账号
        /// </summary>
        private static IResult UnbanAccount(
            ClaimsPrincipal user,
            string email)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var account = FindAccountByEmail(email);
            if (account == null)
                return Results.Json(AdminApiResponse.Fail($"账号 '{email}' 不存在"));

            account.Banned = false;
            account.ExpiryDate = DateTime.MinValue;
            account.BanReason = null;

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 账号 {email} 已解封");
            return Results.Json(AdminApiResponse.Ok($"账号 '{email}' 已解封"));
        }

        /// <summary>
        /// 重置账号密码
        /// </summary>
        private static IResult ResetPassword(
            ClaimsPrincipal user,
            string email,
            ResetPasswordAdminRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
                return Results.Json(AdminApiResponse.Fail("密码至少需要6个字符"));

            var account = FindAccountByEmail(email);
            if (account == null)
                return Results.Json(AdminApiResponse.Fail($"账号 '{email}' 不存在"));

            // 不能重置比自己权限高的账号的密码
            if (account.Identify >= JwtHelper.GetIdentity(user))
                return Results.Json(AdminApiResponse.Fail("无法重置权限不低于自己的账号密码"));

            account.Password = SEnvir.CreateHash(request.NewPassword);
            account.RealPassword = SEnvir.CreateHash(Functions.CalcMD5($"{email}-{request.NewPassword}"));

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 账号 {email} 密码已重置");
            return Results.Json(AdminApiResponse.Ok($"账号 '{email}' 密码已重置"));
        }

        /// <summary>
        /// 调整账号身份
        /// </summary>
        private static IResult UpdateIdentity(
            ClaimsPrincipal user,
            string email,
            UpdateIdentityRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.SuperAdmin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (!Enum.TryParse<AccountIdentity>(request.Identity, out var newIdentity))
                return Results.Json(AdminApiResponse.Fail($"无效的身份类型: {request.Identity}"));

            var account = FindAccountByEmail(email);
            if (account == null)
                return Results.Json(AdminApiResponse.Fail($"账号 '{email}' 不存在"));

            account.Identify = newIdentity;
            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 账号 {email} 身份已调整为 {newIdentity}");
            return Results.Json(AdminApiResponse.Ok($"账号 '{email}' 身份已调整为 {newIdentity}"));
        }

        /// <summary>
        /// 删除账号
        /// </summary>
        private static IResult DeleteAccount(ClaimsPrincipal user, string email)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.SuperAdmin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var account = FindAccountByEmail(email);
            if (account == null)
                return Results.Json(AdminApiResponse.Fail($"账号 '{email}' 不存在"));

            account.Delete();
            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 账号 {email} 已被删除");
            return Results.Json(AdminApiResponse.Ok($"账号 '{email}' 已删除"));
        }

        /// <summary>
        /// 按邮箱查找账号
        /// </summary>
        private static AccountInfo? FindAccountByEmail(string email)
        {
            var accounts = SEnvir.AccountInfoList;
            if (accounts == null) return null;

            for (int i = 0; i < accounts.Count; i++)
            {
                if (string.Equals(accounts[i].EMailAddress, email, StringComparison.OrdinalIgnoreCase))
                    return accounts[i];
            }
            return null;
        }
    }

    #region DTOs

    /// <summary>
    /// 账号列表 DTO
    /// </summary>
    public class AccountAdminDto
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = "";

        [JsonPropertyName("identity")]
        public string Identity { get; set; } = "";

        [JsonPropertyName("banned")]
        public bool Banned { get; set; }

        [JsonPropertyName("banReason")]
        public string? BanReason { get; set; }

        [JsonPropertyName("creationDate")]
        public DateTime CreationDate { get; set; }

        [JsonPropertyName("lastLogin")]
        public DateTime LastLogin { get; set; }

        [JsonPropertyName("lastIP")]
        public string LastIP { get; set; } = "";

        [JsonPropertyName("characterCount")]
        public int CharacterCount { get; set; }

        [JsonPropertyName("gold")]
        public long Gold { get; set; }

        [JsonPropertyName("gameGold")]
        public int GameGold { get; set; }

        [JsonPropertyName("observer")]
        public bool Observer { get; set; }
    }

    /// <summary>
    /// 封禁账号请求
    /// </summary>
    public class BanAccountRequest
    {
        [JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// 重置密码请求
    /// </summary>
    public class ResetPasswordAdminRequest
    {
        [JsonPropertyName("newPassword")]
        public string NewPassword { get; set; } = "";
    }

    /// <summary>
    /// 调整身份请求
    /// </summary>
    public class UpdateIdentityRequest
    {
        [JsonPropertyName("identity")]
        public string Identity { get; set; } = "";
    }

    #endregion
}
