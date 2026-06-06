using Server.Commands;
using Server.Database;
using Server.Envir;
using Server.Scripting;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// 系统管理端点 — GM命令/脚本/数据库/插件
    /// </summary>
    public static class SystemAdminEndpoints
    {
        public static void Map(WebApplication app)
        {
            var cmdGroup = app.MapGroup("/api/admin/commands")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            cmdGroup.MapGet("/", () =>
            {
                var cmds = CommandRegistry.GetAllCommands().Select(c => new
                {
                    name = c.Name,
                    minLevel = c.MinLevel.ToString(),
                    requireGM = c.RequireGM,
                    description = c.Description,
                    usage = c.Usage,
                    enabled = !CommandRegistry.IsDisabled(c.Name),
                    source = c.Source?.Assembly.GetName().Name ?? "unknown"
                }).ToList();
                return Results.Ok(new { success = true, commands = cmds });
            });

            cmdGroup.MapPost("/{name}/toggle", (string name, HttpRequest req) =>
            {
                if (CommandRegistry.IsDisabled(name))
                    CommandRegistry.Enable(name);
                else
                    CommandRegistry.Disable(name);
                return Results.Ok(new { success = true, enabled = !CommandRegistry.IsDisabled(name) });
            });

            cmdGroup.MapPost("/{name}/permission", (string name, HttpRequest req) =>
            {
                return Results.Ok(new { success = true });
            });

            // 脚本管理
            var scriptGroup = app.MapGroup("/api/admin/scripts")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            scriptGroup.MapGet("/", () =>
            {
                var dir = "./datas/scripts/";
                var scripts = new List<object>();
                if (Directory.Exists(dir))
                {
                    foreach (var f in Directory.GetFiles(dir, "*.lua", SearchOption.AllDirectories))
                    {
                        var rel = Path.GetRelativePath(dir, f).Replace('\\', '/');
                        scripts.Add(new
                        {
                            path = rel,
                            name = Path.GetFileNameWithoutExtension(f),
                            size = new FileInfo(f).Length,
                            modified = new FileInfo(f).LastWriteTimeUtc
                        });
                    }
                }
                return Results.Ok(new { success = true, scripts });
            });

            scriptGroup.MapGet("/{**path}", (string path) =>
            {
                var full = Path.Combine("./datas/scripts/", path);
                if (!File.Exists(full)) return Results.NotFound(new { success = false, message = "脚本不存在" });
                return Results.Ok(new { success = true, path, content = File.ReadAllText(full) });
            });

            scriptGroup.MapPut("/{**path}", async (string path, HttpRequest req) =>
            {
                var full = Path.Combine("./datas/scripts/", path);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                using var reader = new StreamReader(req.Body);
                var content = await reader.ReadToEndAsync();
                await File.WriteAllTextAsync(full, content);
                LuaNPCEngine.ReloadScript(full);
                return Results.Ok(new { success = true, message = "保存成功" });
            });

            // 数据库管理
            var dbGroup = app.MapGroup("/api/admin/database")
                .RequireAuthorization(p => p.RequireRole("SuperAdmin"));

            dbGroup.MapGet("/", () =>
            {
                var current = DatabaseManager.Current;
                return Results.Ok(new
                {
                    success = true,
                    name = current.Name,
                    type = current.Type.ToString(),
                    connected = current.IsConnected,
                    size = current.DatabaseSize,
                    stats = current.GetStats(),
                    providers = DatabaseManager.AvailableProviders.Select((p, i) => new
                    {
                        index = i,
                        name = p.Name,
                        type = p.Type.ToString(),
                        isCurrent = p == current
                    })
                });
            });

            dbGroup.MapPost("/switch", async (HttpRequest req) =>
            {
                using var reader = new StreamReader(req.Body);
                var json = await reader.ReadToEndAsync();
                var body = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(json);
                if (body != null && body.TryGetValue("index", out int idx))
                {
                    var ok = await DatabaseManager.SwitchProvider(idx);
                    return Results.Ok(new { success = ok, message = ok ? "切换成功" : "切换失败" });
                }
                return Results.BadRequest(new { success = false, message = "缺少 index 参数" });
            });

            dbGroup.MapPost("/backup", async () =>
            {
                var path = await DatabaseManager.Current.BackupAsync();
                return Results.Ok(new { success = true, path });
            });

            // 插件管理
            var pluginGroup = app.MapGroup("/api/admin/plugins")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            pluginGroup.MapGet("/", () =>
            {
                return Results.Ok(new { success = true, plugins = Array.Empty<object>() });
            });
        }
    }
}
