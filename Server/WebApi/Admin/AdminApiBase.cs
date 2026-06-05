using System.Text.Json.Serialization;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 统一管理 API 响应包装
    /// </summary>
    public sealed class AdminApiResponse<T>
    {
        [JsonPropertyName("success")]
        public bool Success { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("data")]
        public T? Data { get; init; }

        [JsonPropertyName("timestamp")]
        public long Timestamp { get; init; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static AdminApiResponse<T> Ok(T data, string? msg = null) =>
            new() { Success = true, Data = data, Message = msg };

        public static AdminApiResponse<T> Fail(string msg) =>
            new() { Success = false, Message = msg };
    }

    /// <summary>
    /// 统一管理 API 空响应（无 Data 字段）
    /// </summary>
    public sealed class AdminApiResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; init; }

        [JsonPropertyName("message")]
        public string? Message { get; init; }

        [JsonPropertyName("timestamp")]
        public long Timestamp { get; init; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static AdminApiResponse Ok(string? msg = null) =>
            new() { Success = true, Message = msg };

        public static AdminApiResponse Fail(string msg) =>
            new() { Success = false, Message = msg };
    }

    /// <summary>
    /// 分页响应
    /// </summary>
    public sealed class PagedResponse<T>
    {
        [JsonPropertyName("items")]
        public List<T> Items { get; init; } = new();

        [JsonPropertyName("total")]
        public int Total { get; init; }

        [JsonPropertyName("page")]
        public int Page { get; init; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; init; }

        [JsonPropertyName("totalPages")]
        public int TotalPages => (int)Math.Ceiling((double)Total / Math.Max(PageSize, 1));
    }
}
