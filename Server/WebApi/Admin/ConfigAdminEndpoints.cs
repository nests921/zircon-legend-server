using System.ComponentModel;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Library;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 配置管理端点 — 分组查看、热更新、持久化
    /// </summary>
    public static class ConfigAdminEndpoints
    {
        /// <summary>
        /// Config 类中需要跳过的非配置属性
        /// </summary>
        private static readonly HashSet<string> SkipProperties = new(StringComparer.OrdinalIgnoreCase)
        {
            "SuperAdminEmail"
        };

        public static void Map(WebApplication app)
        {
            var group = app.MapGroup("/api/admin/config")
                .RequireAuthorization();

            // 获取全部配置（按分组）
            group.MapGet("/", GetConfig);

            // 修改单个配置属性（热生效）
            group.MapPut("/{property}", UpdateConfigProperty);

            // 保存当前配置到 Server.ini
            group.MapPost("/save", SaveConfig);
        }

        /// <summary>
        /// 获取全部配置，按 [ConfigSection] 分组
        /// </summary>
        private static IResult GetConfig(ClaimsPrincipal user)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.Admin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var configType = typeof(Config);
            var properties = configType.GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.CanRead && p.CanWrite && !SkipProperties.Contains(p.Name))
                .ToList();

            var sections = new Dictionary<string, List<ConfigPropertyDto>>();
            const string defaultSection = "General";
            string currentSection = defaultSection;

            // 按属性声明顺序遍历，非静态属性之间的 ConfigSection 持续生效
            foreach (var prop in properties.OrderBy(p => p.MetadataToken))
            {
                try
                {
                    var sectionAttr = prop.GetCustomAttribute<ConfigSection>();
                    if (sectionAttr != null)
                        currentSection = sectionAttr.Section;

                    if (!sections.ContainsKey(currentSection))
                        sections[currentSection] = new List<ConfigPropertyDto>();

                    var value = prop.GetValue(null);
                    var displayName = prop.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? prop.Name;

                    sections[currentSection].Add(new ConfigPropertyDto
                    {
                        Property = prop.Name,
                        DisplayName = displayName,
                        Value = value?.ToString() ?? "",
                        Type = prop.PropertyType.Name
                    });
                }
                catch (Exception ex)
                {
                    LogService.Log($"读取配置属性 [{prop.Name}] 异常: {ex.Message}");
                }
            }

            LogService.Log($"配置API: 共 {properties.Count} 个属性, {sections.Count} 个分组");

            return Results.Json(AdminApiResponse<object>.Ok(new
            {
                sections,
                propertyCount = properties.Count,
                sectionCount = sections.Count
            }));
        }

        /// <summary>
        /// 修改单个配置属性（热生效）
        /// </summary>
        private static IResult UpdateConfigProperty(
            ClaimsPrincipal user,
            string property,
            UpdateConfigPropertyRequest request)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.SuperAdmin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            var configType = typeof(Config);
            var prop = configType.GetProperty(property, BindingFlags.Public | BindingFlags.Static);

            if (prop == null || !prop.CanWrite)
                return Results.Json(AdminApiResponse<object>.Fail($"配置属性 '{property}' 不存在"));

            if (SkipProperties.Contains(prop.Name))
                return Results.Json(AdminApiResponse<object>.Fail($"配置属性 '{property}' 不允许通过 API 修改"));

            try
            {
                var convertedValue = ConvertValue(prop.PropertyType, request.Value);
                prop.SetValue(null, convertedValue);

                LogService.Log($"[AdminAPI] 配置已热更新: {property} = {request.Value}");

                return Results.Json(AdminApiResponse<object>.Ok(new
                {
                    property = prop.Name,
                    value = request.Value,
                    type = prop.PropertyType.Name
                }, $"配置 {prop.Name} 已热更新"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse<object>.Fail($"配置更新失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 保存当前运行时配置到 Server.ini
        /// </summary>
        private static IResult SaveConfig(
            ClaimsPrincipal user,
            ConfigService configService)
        {
            if (!JwtHelper.HasMinimumIdentity(user, AccountIdentity.SuperAdmin))
                return Results.Json(AdminApiResponse<object>.Fail("权限不足"));

            try
            {
                var configType = typeof(Config);
                var properties = configType.GetProperties(BindingFlags.Public | BindingFlags.Static)
                    .Where(p => p.CanRead && p.CanWrite && !SkipProperties.Contains(p.Name))
                    .ToList();

                // 按 section 分组构建 INI 内容
                var sectionGroups = new Dictionary<string, List<PropertyInfo>>
                {
                    ["General"] = new List<PropertyInfo>()
                };

                foreach (var prop in properties)
                {
                    var sectionAttr = prop.GetCustomAttribute<ConfigSection>();
                    var sectionName = sectionAttr?.Section ?? "General";
                    if (!sectionGroups.ContainsKey(sectionName))
                        sectionGroups[sectionName] = new List<PropertyInfo>();
                    sectionGroups[sectionName].Add(prop);
                }

                // 写入 INI 文件
                var configPath = "./datas/Server.ini";
                using var writer = new StreamWriter(configPath, false);

                foreach (var kvp in sectionGroups)
                {
                    writer.WriteLine($"[{kvp.Key}]");
                    foreach (var prop in kvp.Value)
                    {
                        var value = prop.GetValue(null);
                        var strValue = value?.ToString() ?? "";
                        // 对 TimeSpan 类型做友好序列化
                        if (value is TimeSpan ts)
                            strValue = ts.TotalSeconds.ToString("F0");
                        writer.WriteLine($"{prop.Name}={strValue}");
                    }
                    writer.WriteLine();
                }

                LogService.Log("[AdminAPI] 配置已保存到 Server.ini");
                return Results.Json(AdminApiResponse.Ok("配置已持久化到 Server.ini"));
            }
            catch (Exception ex)
            {
                return Results.Json(AdminApiResponse.Fail($"保存失败: {ex.Message}"));
            }
        }

        /// <summary>
        /// 类型安全的配置值转换
        /// </summary>
        private static object? ConvertValue(Type targetType, string? value)
        {
            if (value == null)
                return null;

            if (targetType == typeof(string))
                return value;

            if (targetType == typeof(int) || targetType == typeof(int?))
                return int.Parse(value);

            if (targetType == typeof(bool) || targetType == typeof(bool?))
                return bool.Parse(value);

            if (targetType == typeof(short) || targetType == typeof(short?))
                return short.Parse(value);

            if (targetType == typeof(long) || targetType == typeof(long?))
                return long.Parse(value);

            if (targetType == typeof(byte) || targetType == typeof(byte?))
                return byte.Parse(value);

            if (targetType == typeof(ushort) || targetType == typeof(ushort?))
                return ushort.Parse(value);

            if (targetType == typeof(uint) || targetType == typeof(uint?))
                return uint.Parse(value);

            if (targetType == typeof(float) || targetType == typeof(float?))
                return float.Parse(value);

            if (targetType == typeof(double) || targetType == typeof(double?))
                return double.Parse(value);

            if (targetType == typeof(decimal) || targetType == typeof(decimal?))
                return decimal.Parse(value);

            if (targetType == typeof(TimeSpan))
            {
                // 优先解析秒数，再尝试 TimeSpan.Parse
                if (double.TryParse(value, out var seconds))
                    return TimeSpan.FromSeconds(seconds);
                return TimeSpan.Parse(value);
            }

            if (targetType == typeof(DateTime))
                return DateTime.Parse(value);

            if (targetType.IsEnum)
                return Enum.Parse(targetType, value, ignoreCase: true);

            throw new NotSupportedException($"不支持的类型: {targetType.Name}");
        }
    }

    #region DTOs

    /// <summary>
    /// 配置属性 DTO
    /// </summary>
    public class ConfigPropertyDto
    {
        [JsonPropertyName("property")]
        public string Property { get; set; } = "";

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = "";

        [JsonPropertyName("value")]
        public string Value { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";
    }

    /// <summary>
    /// 更新配置属性请求
    /// </summary>
    public class UpdateConfigPropertyRequest
    {
        [JsonPropertyName("value")]
        public string Value { get; set; } = "";
    }

    #endregion
}
