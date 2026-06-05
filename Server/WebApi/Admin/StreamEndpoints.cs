using System.Text.Json;
using Server.Envir;
using Server.Envir.MapZone;
using Zircon.Server.Models.Bots;

namespace Server.WebApi.Admin
{
    /// <summary>
    /// SSE 实时数据流端点
    /// </summary>
    public static class StreamEndpoints
    {
        /// <summary>
        /// 上一个日志快照的位置（用于增量推送）
        /// </summary>
        private static int _lastLogSnapshotIndex;

        /// <summary>
        /// 注册 SSE 端点
        /// </summary>
        public static void Map(WebApplication app)
        {
            // 仪表盘实时数据流（无需认证）
            app.MapGet("/api/admin/stream/dashboard", async (HttpContext context) =>
            {
                context.Response.ContentType = "text/event-stream";
                context.Response.Headers.CacheControl = "no-cache";
                context.Response.Headers["X-Accel-Buffering"] = "no";

                var writer = new StreamWriter(context.Response.Body);

                try
                {
                    while (!context.RequestAborted.IsCancellationRequested)
                    {
                        var zoneLoads = new List<object>();
                        foreach (var zone in MapZoneManager.Zones)
                        {
                            zoneLoads.Add(new
                            {
                                zoneId = zone.ZoneId,
                                players = zone.Players.Count,
                                activeObjects = zone.ActiveObjects.Count,
                                ticksPerSecond = zone.TicksPerSecond,
                                maps = zone.Maps.Count
                            });
                        }

                        var data = new
                        {
                            timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                            players = SEnvir.Players.Count,
                            memoryMb = GC.GetTotalMemory(false) / (1024 * 1024),
                            uptime = (DateTime.UtcNow - SEnvir.StartTime).TotalSeconds,
                            connections = NetworkService.Connections.Count,
                            bots = BotManager.ActiveBots.Count,
                            zones = zoneLoads
                        };

                        await writer.WriteAsync($"data: {JsonSerializer.Serialize(data)}\n\n");
                        await writer.FlushAsync();
                        await Task.Delay(1000);
                    }
                }
                catch (OperationCanceledException)
                {
                    // 客户端断开连接，正常退出
                }
                catch (Exception ex)
                {
                    LogService.Log($"[SSE Dashboard] {ex.Message}");
                }
            });

            // 实时日志流（无需认证）
            app.MapGet("/api/admin/stream/logs", async (HttpContext context) =>
            {
                context.Response.ContentType = "text/event-stream";
                context.Response.Headers.CacheControl = "no-cache";
                context.Response.Headers["X-Accel-Buffering"] = "no";

                var writer = new StreamWriter(context.Response.Body);
                var lastIndex = _lastLogSnapshotIndex;

                try
                {
                    while (!context.RequestAborted.IsCancellationRequested)
                    {
                        var logs = LogService.DisplayLogs.ToArray();
                        if (logs.Length > lastIndex)
                        {
                            for (int i = lastIndex; i < logs.Length; i++)
                            {
                                await writer.WriteAsync($"data: {JsonSerializer.Serialize(new { type = "log", message = logs[i] })}\n\n");
                            }
                            lastIndex = logs.Length;
                            _lastLogSnapshotIndex = logs.Length;
                            await writer.FlushAsync();
                        }

                        await Task.Delay(500);
                    }
                }
                catch (OperationCanceledException)
                {
                    // 客户端断开连接，正常退出
                }
                catch (Exception ex)
                {
                    LogService.Log($"[SSE Logs] {ex.Message}");
                }
            });
        }
    }
}
