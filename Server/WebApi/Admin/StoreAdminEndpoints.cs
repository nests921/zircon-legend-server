using System.Security.Claims;
using System.Text.Json.Serialization;
using Library;
using Library.SystemModels;
using Server.DBModels;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 商城管理端点
    /// </summary>
    public static class StoreAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/store")
                .RequireAuthorization();

            // 商店物品列表
            group.MapGet("/", GetStoreItems);

            // 添加商店物品
            group.MapPost("/", AddStoreItem);

            // 编辑商店物品
            group.MapPut("/{id:int}", UpdateStoreItem);

            // 删除商店物品
            group.MapDelete("/{id:int}", DeleteStoreItem);

            // 销售记录
            group.MapGet("/sales", GetSalesRecords);
        }

        /// <summary>
        /// 获取商店物品列表
        /// </summary>
        private static IResult GetStoreItems(ClaimsPrincipal user)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var storeList = SEnvir.StoreInfoList?.Binding;
            if (storeList == null)
                return Results.Json(AdminApiResponse<List<StoreItemDto>>.Ok(new List<StoreItemDto>()));

            var result = new List<StoreItemDto>();
            for (int i = 0; i < storeList.Count; i++)
            {
                var s = storeList[i];
                result.Add(new StoreItemDto
                {
                    Id = s.Index,
                    ItemIndex = s.Item?.Index ?? 0,
                    ItemName = s.Item?.ItemName ?? "未知物品",
                    Price = s.Price,
                    HuntGoldPrice = s.HuntGoldPrice,
                    Category = s.Filter ?? "",
                    Available = s.Available,
                    Stock = s.Duration
                });
            }

            return Results.Json(AdminApiResponse<List<StoreItemDto>>.Ok(result));
        }

        /// <summary>
        /// 添加商店物品
        /// </summary>
        private static IResult AddStoreItem(ClaimsPrincipal user, AddStoreItemRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var item = FindItem(request.ItemIndex);
            if (item == null)
                return Results.Json(AdminApiResponse<object>.Fail($"物品 #{request.ItemIndex} 不存在"));

            var storeInfo = SEnvir.StoreInfoList.CreateNewObject();
            storeInfo.Item = item;
            storeInfo.Price = request.Price;
            storeInfo.HuntGoldPrice = request.HuntGoldPrice ?? 0;
            storeInfo.Filter = request.Category ?? "";
            storeInfo.Available = request.Stock > 0;
            storeInfo.Duration = request.Stock;

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 商店物品已添加: {item.ItemName}, 价格={request.Price}");

            return Results.Json(AdminApiResponse.Ok("商店物品添加成功"));
        }

        /// <summary>
        /// 编辑商店物品
        /// </summary>
        private static IResult UpdateStoreItem(ClaimsPrincipal user, int id, UpdateStoreItemRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var storeInfo = FindStoreItem(id);
            if (storeInfo == null)
                return Results.Json(AdminApiResponse<object>.Fail($"商店物品 #{id} 不存在"));

            if (request.ItemIndex.HasValue)
            {
                var item = FindItem(request.ItemIndex.Value);
                if (item == null)
                    return Results.Json(AdminApiResponse<object>.Fail($"物品 #{request.ItemIndex.Value} 不存在"));
                storeInfo.Item = item;
            }
            if (request.Price.HasValue) storeInfo.Price = request.Price.Value;
            if (request.HuntGoldPrice.HasValue) storeInfo.HuntGoldPrice = request.HuntGoldPrice.Value;
            if (request.Category != null) storeInfo.Filter = request.Category;
            if (request.Stock.HasValue)
            {
                storeInfo.Available = request.Stock.Value > 0;
                storeInfo.Duration = request.Stock.Value;
            }

            SEnvir.SaveUserDatas();
            LogService.Log($"[AdminAPI] 商店物品已更新: #{id}");

            return Results.Json(AdminApiResponse.Ok("商店物品更新成功"));
        }

        /// <summary>
        /// 删除商店物品
        /// </summary>
        private static IResult DeleteStoreItem(ClaimsPrincipal user, int id)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var storeList = SEnvir.StoreInfoList;
            var binding = storeList?.Binding;
            if (binding == null)
                return Results.Json(AdminApiResponse<object>.Fail("商店列表为空"));

            for (int i = 0; i < binding.Count; i++)
            {
                if (binding[i].Index == id)
                {
                    storeList.Delete(i);
                    SEnvir.SaveUserDatas();
                    LogService.Log($"[AdminAPI] 商店物品已删除: #{id}");
                    return Results.Json(AdminApiResponse.Ok("商店物品删除成功"));
                }
            }

            return Results.Json(AdminApiResponse<object>.Fail($"商店物品 #{id} 不存在"));
        }

        /// <summary>
        /// 获取销售记录
        /// </summary>
        private static IResult GetSalesRecords(ClaimsPrincipal user, int page = 1, int pageSize = 20)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 100) pageSize = 20;

            var sales = SEnvir.GameStoreSaleList?.Binding;
            if (sales == null || sales.Count == 0)
                return Results.Json(AdminApiResponse<PagedResponse<SaleRecordDto>>.Ok(
                    new PagedResponse<SaleRecordDto> { Page = page, PageSize = pageSize }));

            var list = new List<GameStoreSale>(sales.Count);
            for (int i = 0; i < sales.Count; i++)
                list.Add(sales[i]);

            list.Sort((a, b) => b.Date.CompareTo(a.Date));

            var total = list.Count;
            var paged = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var result = paged.Select(s => new SaleRecordDto
            {
                Id = s.Index,
                ItemName = s.Item?.ItemName ?? "未知物品",
                AccountEmail = s.Account?.EMailAddress ?? "",
                Price = s.Price,
                Count = (int)s.Count,
                Date = s.Date,
                HuntGold = s.HuntGold
            }).ToList();

            return Results.Json(AdminApiResponse<PagedResponse<SaleRecordDto>>.Ok(
                new PagedResponse<SaleRecordDto>
                {
                    Items = result,
                    Total = total,
                    Page = page,
                    PageSize = pageSize
                }));
        }

        private static ItemInfo? FindItem(int index)
        {
            var items = SEnvir.ItemInfoList?.Binding;
            if (items == null) return null;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Index == index) return items[i];
            }
            return null;
        }

        private static StoreInfo? FindStoreItem(int id)
        {
            var storeList = SEnvir.StoreInfoList?.Binding;
            if (storeList == null) return null;
            for (int i = 0; i < storeList.Count; i++)
            {
                if (storeList[i].Index == id) return storeList[i];
            }
            return null;
        }
    }

    #region DTOs

    /// <summary>
    /// 商店物品 DTO
    /// </summary>
    public class StoreItemDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("itemIndex")]
        public int ItemIndex { get; set; }

        [JsonPropertyName("itemName")]
        public string ItemName { get; set; } = "";

        [JsonPropertyName("price")]
        public int Price { get; set; }

        [JsonPropertyName("huntGoldPrice")]
        public int HuntGoldPrice { get; set; }

        [JsonPropertyName("category")]
        public string Category { get; set; } = "";

        [JsonPropertyName("available")]
        public bool Available { get; set; }

        [JsonPropertyName("stock")]
        public int Stock { get; set; }
    }

    /// <summary>
    /// 添加商店物品请求
    /// </summary>
    public class AddStoreItemRequest
    {
        [JsonPropertyName("itemIndex")]
        public int ItemIndex { get; set; }

        [JsonPropertyName("price")]
        public int Price { get; set; }

        [JsonPropertyName("huntGoldPrice")]
        public int? HuntGoldPrice { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("stock")]
        public int Stock { get; set; }
    }

    /// <summary>
    /// 编辑商店物品请求
    /// </summary>
    public class UpdateStoreItemRequest
    {
        [JsonPropertyName("itemIndex")]
        public int? ItemIndex { get; set; }

        [JsonPropertyName("price")]
        public int? Price { get; set; }

        [JsonPropertyName("huntGoldPrice")]
        public int? HuntGoldPrice { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("stock")]
        public int? Stock { get; set; }
    }

    /// <summary>
    /// 销售记录 DTO
    /// </summary>
    public class SaleRecordDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("itemName")]
        public string ItemName { get; set; } = "";

        [JsonPropertyName("accountEmail")]
        public string AccountEmail { get; set; } = "";

        [JsonPropertyName("price")]
        public int Price { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; }

        [JsonPropertyName("date")]
        public DateTime Date { get; set; }

        [JsonPropertyName("huntGold")]
        public bool HuntGold { get; set; }
    }

    #endregion
}
