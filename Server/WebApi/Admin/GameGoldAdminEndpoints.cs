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
    /// 元宝管理端点
    /// </summary>
    public static class GameGoldAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/gamegold")
                .RequireAuthorization();

            // 充值记录列表（分页）
            group.MapGet("/", GetPayments);

            // 手动发放元宝
            group.MapPost("/give", GiveGameGold);

            // 退款
            group.MapPost("/refund", RefundPayment);

            // 统计
            group.MapGet("/stats", GetStats);
        }

        /// <summary>
        /// 获取充值记录列表（分页）
        /// </summary>
        private static IResult GetPayments(
            ClaimsPrincipal user,
            int page = 1,
            int pageSize = 20)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 100) pageSize = 20;

            var payments = SEnvir.GameGoldPaymentList?.Binding;
            if (payments == null || payments.Count == 0)
                return Results.Json(AdminApiResponse<PagedResponse<GameGoldPaymentDto>>.Ok(
                    new PagedResponse<GameGoldPaymentDto> { Page = page, PageSize = pageSize }));

            var list = new List<GameGoldPayment>(payments.Count);
            for (int i = 0; i < payments.Count; i++)
                list.Add(payments[i]);

            list.Sort((a, b) => string.Compare(b.PaymentDate, a.PaymentDate, StringComparison.Ordinal));

            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var result = paged.Select(p => new GameGoldPaymentDto
            {
                Id = p.Index,
                AccountEmail = p.Receiver_EMail ?? p.Account?.EMailAddress ?? "",
                CharacterName = p.CharacterName ?? "",
                Amount = p.GameGoldAmount,
                Status = p.Status ?? "",
                TransactionID = p.TransactionID ?? "",
                PaymentDate = p.PaymentDate ?? "",
                Price = p.Price,
                Error = p.Error
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<GameGoldPaymentDto>>.Ok(
                new PagedResponse<GameGoldPaymentDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        /// <summary>
        /// 手动发放元宝
        /// </summary>
        private static IResult GiveGameGold(ClaimsPrincipal user, GiveGameGoldRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (string.IsNullOrWhiteSpace(request.AccountEmail))
                return Results.Json(AdminApiResponse<object>.Fail("账号邮箱不能为空"));

            if (request.Amount <= 0)
                return Results.Json(AdminApiResponse<object>.Fail("发放数量必须大于0"));

            var account = FindAccountByEmail(request.AccountEmail);
            if (account == null)
                return Results.Json(AdminApiResponse<object>.Fail($"账号 '{request.AccountEmail}' 不存在"));

            account.GameGold += request.Amount;

            // 创建一条充值记录
            var payment = SEnvir.GameGoldPaymentList.CreateNewObject();
            payment.Account = account;
            payment.Receiver_EMail = account.EMailAddress;
            payment.GameGoldAmount = request.Amount;
            payment.Status = "Completed";
            payment.TransactionID = $"MANUAL-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}";
            payment.TransactionType = "Manual";
            payment.PaymentDate = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            payment.Name = request.Reason ?? "管理员手动发放";

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 元宝已发放: {request.AccountEmail}, 数量={request.Amount}, 原因={request.Reason}");

            return Results.Json(AdminApiResponse.Ok($"已向 {request.AccountEmail} 发放 {request.Amount} 元宝"));
        }

        /// <summary>
        /// 退款
        /// </summary>
        private static IResult RefundPayment(ClaimsPrincipal user, RefundPaymentRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (string.IsNullOrWhiteSpace(request.PaymentId))
                return Results.Json(AdminApiResponse<object>.Fail("支付ID不能为空"));

            var payment = FindPaymentByTransactionId(request.PaymentId);
            if (payment == null)
                return Results.Json(AdminApiResponse<object>.Fail($"支付记录 '{request.PaymentId}' 不存在"));

            if (payment.Status == "Refunded")
                return Results.Json(AdminApiResponse<object>.Fail("该支付已经退款"));

            // 扣回元宝
            if (payment.Account != null)
            {
                payment.Account.GameGold -= payment.GameGoldAmount;
            }

            payment.Status = "Refunded";
            payment.Error = true;

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 支付已退款: {request.PaymentId}");

            return Results.Json(AdminApiResponse.Ok($"支付 {request.PaymentId} 已退款"));
        }

        /// <summary>
        /// 获取充值统计
        /// </summary>
        private static IResult GetStats(ClaimsPrincipal user)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var payments = SEnvir.GameGoldPaymentList?.Binding;
            var accounts = SEnvir.AccountInfoList?.Binding;

            long totalRecharge = 0;
            long todayRecharge = 0;
            var todayStr = DateTime.UtcNow.ToString("yyyy-MM-dd");

            if (payments != null)
            {
                for (int i = 0; i < payments.Count; i++)
                {
                    var p = payments[i];
                    if (p.Status == "Refunded") continue;
                    totalRecharge += p.GameGoldAmount;

                    if (p.PaymentDate != null && p.PaymentDate.StartsWith(todayStr))
                    {
                        todayRecharge += p.GameGoldAmount;
                    }
                }
            }

            var totalUsers = accounts?.Count ?? 0;

            return Results.Json(AdminApiResponse<object>.Ok(new GameGoldStatsDto
            {
                TotalRecharge = totalRecharge,
                TodayRecharge = todayRecharge,
                TotalUsers = totalUsers
            }));
        }

        private static AccountInfo? FindAccountByEmail(string email)
        {
            var accounts = SEnvir.AccountInfoList?.Binding;
            if (accounts == null) return null;
            for (int i = 0; i < accounts.Count; i++)
            {
                if (string.Equals(accounts[i].EMailAddress, email, StringComparison.OrdinalIgnoreCase))
                    return accounts[i];
            }
            return null;
        }

        private static GameGoldPayment? FindPaymentByTransactionId(string transactionId)
        {
            var payments = SEnvir.GameGoldPaymentList?.Binding;
            if (payments == null) return null;
            for (int i = 0; i < payments.Count; i++)
            {
                if (string.Equals(payments[i].TransactionID, transactionId, StringComparison.OrdinalIgnoreCase))
                    return payments[i];
            }
            return null;
        }
    }

    #region DTOs

    /// <summary>
    /// 充值记录 DTO
    /// </summary>
    public class GameGoldPaymentDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("accountEmail")]
        public string AccountEmail { get; set; } = "";

        [JsonPropertyName("characterName")]
        public string CharacterName { get; set; } = "";

        [JsonPropertyName("amount")]
        public int Amount { get; set; }

        [JsonPropertyName("status")]
        public string Status { get; set; } = "";

        [JsonPropertyName("transactionID")]
        public string TransactionID { get; set; } = "";

        [JsonPropertyName("paymentDate")]
        public string PaymentDate { get; set; } = "";

        [JsonPropertyName("price")]
        public decimal Price { get; set; }

        [JsonPropertyName("error")]
        public bool Error { get; set; }
    }

    /// <summary>
    /// 手动发放元宝请求
    /// </summary>
    public class GiveGameGoldRequest
    {
        [JsonPropertyName("accountEmail")]
        public string AccountEmail { get; set; } = "";

        [JsonPropertyName("amount")]
        public int Amount { get; set; }

        [JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// 退款请求
    /// </summary>
    public class RefundPaymentRequest
    {
        [JsonPropertyName("paymentId")]
        public string PaymentId { get; set; } = "";
    }

    /// <summary>
    /// 元宝统计 DTO
    /// </summary>
    public class GameGoldStatsDto
    {
        [JsonPropertyName("totalRecharge")]
        public long TotalRecharge { get; set; }

        [JsonPropertyName("todayRecharge")]
        public long TodayRecharge { get; set; }

        [JsonPropertyName("totalUsers")]
        public int TotalUsers { get; set; }
    }

    #endregion
}
