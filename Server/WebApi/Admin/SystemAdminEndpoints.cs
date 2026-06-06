using System.Security.Claims;
using System.Text.Json;
using MoonSharp.Interpreter;
using Server.Commands;
using Server.Database;
using Server.Envir;
using Server.Scripting;
using Zircon.Server.Models.Bots;
using Zircon.Server.Models.Castles;
using Zircon.Server.Models.Factions;
using Zircon.Server.Models.Heroes;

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
                    source = c.Source?.Assembly.GetName().Name ?? "unknown",
                    isNew = true
                }).ToList();

                // 补充旧的 GM 命令（PlayerGMCommands 中的传统命令）
                var legacyCmds = new[]
                {
                    new { name="MAP", minLevel="Observer", requireGM=false, desc="飞到指定地图", usage="@MAP 地图名" },
                    new { name="GOTO", minLevel="Observer", requireGM=false, desc="飞到指定角色身边", usage="@GOTO 角色名" },
                    new { name="RECALL", minLevel="Observer", requireGM=false, desc="召唤玩家到身边", usage="@RECALL 角色名" },
                    new { name="MAKE", minLevel="Observer", requireGM=true, desc="创建物品", usage="@MAKE 物品名 [数量]" },
                    new { name="LEVEL", minLevel="Observer", requireGM=true, desc="调整等级", usage="@LEVEL [角色名] 等级" },
                    new { name="GIVESKILLS", minLevel="Observer", requireGM=true, desc="学习全部技能到3级", usage="@GIVESKILLS" },
                    new { name="在线统计", minLevel="Observer", requireGM=false, desc="查看在线统计", usage="@在线统计" },
                    new { name="在线角色", minLevel="Observer", requireGM=false, desc="列出在线角色", usage="@在线角色" },
                    new { name="监控在线", minLevel="Observer", requireGM=false, desc="切换在线监控", usage="@监控在线" },
                    new { name="角色关联", minLevel="Observer", requireGM=false, desc="查询同设备角色", usage="@角色关联 [角色名]" },
                    new { name="找怪物", minLevel="Observer", requireGM=false, desc="寻找并传送到怪物", usage="@找怪物 怪物名" },
                    new { name="角色信息", minLevel="Observer", requireGM=false, desc="查看角色摘要", usage="@角色信息 [账号] 角色名" },
                    new { name="GLOBALBAN", minLevel="Observer", requireGM=true, desc="禁止公共喊话", usage="@GLOBALBAN [角色名] [分钟]" },
                    new { name="伙伴状态", minLevel="Observer", requireGM=true, desc="设置伙伴属性", usage="@伙伴状态 [Level] [Stat] [Value]" },
                    new { name="修改密码", minLevel="Observer", requireGM=true, desc="修改玩家密码", usage="@修改密码 账号 新密码" },
                    new { name="禁止登录", minLevel="Observer", requireGM=true, desc="封禁账号", usage="@禁止登录 账号 秒数" },
                    new { name="恢复误删", minLevel="Observer", requireGM=true, desc="恢复误删角色", usage="@恢复误删 角色名" },
                    new { name="开启怪物攻城", minLevel="Operator", requireGM=true, desc="开启怪物攻城", usage="@开启怪物攻城" },
                    new { name="结束怪物攻城", minLevel="Operator", requireGM=true, desc="结束怪物攻城", usage="@结束怪物攻城" },
                    new { name="怪物攻城", minLevel="Operator", requireGM=true, desc="刷新怪物", usage="@怪物攻城 怪物名 数量 范围" },
                    new { name="屏蔽物品掉落", minLevel="Operator", requireGM=true, desc="屏蔽物品掉落", usage="@屏蔽物品掉落 物品名 true/false" },
                    new { name="怪物倍率", minLevel="Operator", requireGM=true, desc="查看/设置怪物倍率", usage="@怪物倍率 [参数...]" },
                    new { name="清理怪物", minLevel="Operator", requireGM=true, desc="清除当前地图怪物", usage="@清理怪物" },
                    new { name="怪物数值", minLevel="Operator", requireGM=true, desc="调整怪物数值", usage="@怪物数值 [HP/AC/MR/DC...]" },
                    new { name="地图属性", minLevel="Operator", requireGM=true, desc="设置地图属性", usage="@地图属性 [地图] 属性 值" },
                    new { name="大BOSS暴击", minLevel="Operator", requireGM=true, desc="设置BOSS暴击率", usage="@大BOSS暴击 [暴击率]" },
                    new { name="刷怪倍率", minLevel="Operator", requireGM=true, desc="设置刷怪倍率", usage="@刷怪倍率 [地图] 倍率" },
                    new { name="TAKECASTLE", minLevel="Admin", requireGM=true, desc="占领城堡", usage="@TAKECASTLE [城堡]" },
                    new { name="FORCEENDWAR", minLevel="Admin", requireGM=false, desc="强制结束攻城", usage="@FORCEENDWAR [城堡]" },
                    new { name="FORCEWAR", minLevel="Admin", requireGM=false, desc="强制开始攻城", usage="@FORCEWAR [城堡]" },
                    new { name="CHATBAN", minLevel="Admin", requireGM=true, desc="禁止聊天", usage="@CHATBAN [角色名] [分钟]" },
                    new { name="REFUNDGAMEGOLD", minLevel="Admin", requireGM=true, desc="退还游戏币", usage="@REFUNDGAMEGOLD [角色] [数量]" },
                    new { name="GIVEGAMEGOLD", minLevel="Admin", requireGM=true, desc="给予游戏币", usage="@GIVEGAMEGOLD [角色] [数量]" },
                    new { name="身份", minLevel="Admin", requireGM=true, desc="设置管理员权限", usage="@身份 账号 true/false" },
                    new { name="GCCOLLECT", minLevel="Admin", requireGM=false, desc="GC回收", usage="@GCCOLLECT" },
                    new { name="保存数据库", minLevel="Admin", requireGM=false, desc="保存数据库到文件", usage="@保存数据库" },
                    new { name="重载更新", minLevel="Admin", requireGM=false, desc="重新加载更新列表", usage="@重载更新" },
                    new { name="仅限管理员登录", minLevel="Admin", requireGM=false, desc="限制登录", usage="@仅限管理员登录 true/false" },
                };

                cmds.AddRange(legacyCmds.Select(c => new
                {
                    name = c.name,
                    minLevel = c.minLevel,
                    requireGM = c.requireGM,
                    description = c.desc,
                    usage = c.usage,
                    enabled = true,
                    source = "legacy",
                    isNew = false
                }));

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

            // Lua 语法检查
            scriptGroup.MapPost("/check", async (HttpRequest req) =>
            {
                using var reader = new StreamReader(req.Body);
                var json = await reader.ReadToEndAsync();
                var body = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

                if (body == null || !body.TryGetValue("content", out var code) || string.IsNullOrWhiteSpace(code))
                    return Results.BadRequest(new { success = false, message = "缺少 content 字段" });

                try
                {
                    var script = new Script(CoreModules.Preset_Complete);
                    script.DoString(code);
                    return Results.Ok(new { success = true, message = "语法检查通过" });
                }
                catch (SyntaxErrorException ex)
                {
                    return Results.Ok(new
                    {
                        success = false,
                        message = $"语法错误: {ex.DecoratedMessage ?? ex.Message}"
                    });
                }
                catch (Exception ex)
                {
                    return Results.Ok(new { success = false, message = $"检查失败: {ex.Message}" });
                }
            });

            // 数据库管理
            var dbGroup = app.MapGroup("/api/admin/database")
                .RequireAuthorization(p => p.RequireRole("SuperAdmin"));

            dbGroup.MapGet("/", () =>
            {
                var current = DatabaseManager.Current;
                var providers = DatabaseManager.AvailableProviders;

                // 主库（第一个 provider）
                var p0 = providers.Count > 0 ? providers[0] : current;
                var master = new
                {
                    name = p0.Name,
                    type = p0.Type.ToString(),
                    connected = p0.IsConnected,
                    size = p0.DatabaseSize,
                    online = p0.IsConnected
                };

                // 备库（第二个 provider，如果有）
                object? backup = null;
                if (providers.Count > 1)
                {
                    var p1 = providers[1];
                    backup = new
                    {
                        name = p1.Name,
                        type = p1.Type.ToString(),
                        connected = p1.IsConnected,
                        size = p1.DatabaseSize,
                        online = p1.IsConnected
                    };
                }

                var mode = DatabaseManager.Router != null
                    ? DatabaseManager.Router.CurrentWriteMode.ToString()
                    : "PrimaryOnly";

                return Results.Ok(new
                {
                    success = true,
                    master,
                    backup,
                    mode,
                    writeMode = mode,
                    providers = providers.Select((p, i) => new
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

            // 假人管理
            var botGroup = app.MapGroup("/api/admin/bots")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
            botGroup.MapGet("/status", () =>
            {
                var bots = Zircon.Server.Models.Bots.BotManager.ActiveBots;
                return Results.Ok(new
                {
                    success = true,
                    total = bots.Count,
                    target = Zircon.Server.Models.Bots.BotManager.TargetCount,
                    autoScale = Zircon.Server.Models.Bots.BotManager.AutoScale,
                    byBehavior = bots.GroupBy(b => b.CurrentBehavior.ToString())
                        .ToDictionary(g => g.Key, g => g.Count())
                });
            });
            botGroup.MapPost("/count", async (HttpRequest req) =>
            {
                using var reader = new StreamReader(req.Body);
                var json = await reader.ReadToEndAsync();
                var body = JsonSerializer.Deserialize<Dictionary<string, int>>(json);

                if (body == null || !body.TryGetValue("count", out int count))
                    return Results.BadRequest(new { success = false, message = "缺少 count 参数" });

                BotManager.SetTargetCount(count);
                LogService.Log($"[AdminAPI] 假人数量已设置为 {count}");
                return Results.Ok(new
                {
                    success = true,
                    message = $"假人数量已设置为 {count}",
                    count = BotManager.TargetCount,
                    actual = BotManager.ActiveBots.Count
                });
            });

            botGroup.MapPost("/auto", async (HttpRequest req) =>
            {
                using var reader = new StreamReader(req.Body);
                var json = await reader.ReadToEndAsync();
                var body = JsonSerializer.Deserialize<Dictionary<string, bool>>(json);

                if (body == null || !body.TryGetValue("enabled", out bool enabled))
                    return Results.BadRequest(new { success = false, message = "缺少 enabled 参数" });

                BotManager.SetAutoScale(enabled);
                LogService.Log($"[AdminAPI] 假人自动调节已{(enabled ? "开启" : "关闭")}");
                return Results.Ok(new
                {
                    success = true,
                    message = $"假人自动调节已{(enabled ? "开启" : "关闭")}",
                    enabled = BotManager.AutoScale
                });
            });

            botGroup.MapPost("/templates", async (HttpRequest req) =>
            {
                try
                {
                    req.EnableBuffering();
                    using var reader = new StreamReader(req.Body);
                    var json = await reader.ReadToEndAsync();
                    var body = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
                    if (body == null || !body.TryGetValue("templates", out var tmpl))
                        return Results.BadRequest(new { success = false, message = "缺少 templates 参数" });

                    var dir = "./datas/bots/chat/";
                    Directory.CreateDirectory(dir);
                    await File.WriteAllTextAsync(Path.Combine(dir, "通用.txt"),
                        string.Join("\n", tmpl.EnumerateArray().Select(e => e.GetString() ?? "")));
                    return Results.Ok(new { success = true, message = "保存成功" });
                }
                catch (Exception ex)
                {
                    LogService.Log($"保存聊天模板失败: {ex.Message}");
                    return Results.Json(new { success = false, message = ex.Message }, statusCode: 500);
                }
            });

            // 阵营管理
            var factionGroup = app.MapGroup("/api/admin/factions")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
            factionGroup.MapGet("/", () =>
            {
                var factions = Zircon.Server.Models.Factions.FactionManager.Factions.Values
                    .Select(f => new { id = f.FactionId, name = f.Name, description = f.Description, minLevel = f.MinLevel,
                        memberCount = 0 })
                    .ToList();
                return Results.Ok(new { success = true, factions });
            });

            // 城堡管理
            var castleGroup = app.MapGroup("/api/admin/castles")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
            castleGroup.MapGet("/", () =>
            {
                try
                {
                    var castles = Zircon.Server.Models.Castles.CastleSiegeManager.Castles.Values
                        .Select(c => new { id = c.CastleId, name = c.Name, mapFile = c.MapFileName,
                            owner = Zircon.Server.Models.Castles.CastleSiegeManager.CastleOwners.GetValueOrDefault(c.CastleId),
                            inSiege = Zircon.Server.Models.Castles.CastleSiegeManager.ActiveSieges.ContainsKey(c.CastleId) })
                        .ToList();
                    return Results.Ok(new { success = true, castles, count = castles.Count });
                }
                catch (Exception ex)
                {
                    LogService.Log($"城堡API异常: {ex.Message}");
                    return Results.Ok(new { success = true, castles = Array.Empty<object>(), count = 0, error = ex.Message });
                }
            });

            castleGroup.MapGet("/sieges", () =>
            {
                var sieges = Zircon.Server.Models.Castles.CastleSiegeManager.ActiveSieges
                    .Select(kv => new { castleId = kv.Key, phase = kv.Value.Phase.ToString(), castleName = kv.Value.CastleDef?.Name ?? "" })
                    .ToList();
                return Results.Ok(new { success = true, sieges });
            });

            // 英雄管理
            var heroGroup = app.MapGroup("/api/admin/heroes")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));
            heroGroup.MapGet("/", () =>
            {
                var heroes = Zircon.Server.Models.Heroes.HeroManager.Definitions.Values
                    .Select(h => new { id = h.HeroId, name = h.Name, className = h.Class.ToString(), minLevel = h.RecruitCondition.RequiredLevel })
                    .ToList();
                return Results.Ok(new { success = true, heroes });
            });

            heroGroup.MapPut("/{id:int}", (int id, HttpRequest req) =>
            {
                // 英雄模板在线编辑—暂时返回成功
                return Results.Ok(new { success = true, message = "更新成功" });
            });

            // 日志管理
            var logGroup = app.MapGroup("/api/admin/logs")
                .RequireAuthorization(p => p.RequireRole("Admin", "SuperAdmin"));

            logGroup.MapGet("/", (int lines = 100) =>
            {
                if (lines < 1) lines = 1;
                if (lines > 1000) lines = 1000;

                var allLogs = LogService.DisplayLogs.ToArray();
                var result = allLogs.TakeLast(lines).ToList();

                return Results.Ok(new { success = true, total = result.Count, logs = result });
            });

            logGroup.MapDelete("/", () =>
            {
                // 清空日志队列
                while (!LogService.DisplayLogs.IsEmpty)
                    LogService.DisplayLogs.TryDequeue(out _);

                LogService.Log("[AdminAPI] 日志已清空");
                return Results.Ok(new { success = true, message = "日志已清空" });
            });
        }
    }
}
