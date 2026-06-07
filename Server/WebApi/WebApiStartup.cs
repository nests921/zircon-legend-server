using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Server.Envir;
using Server.WebApi.Auth;
using Server.WebApi.Services;
using Server.WebApi.Endpoints;
using Server.WebApi.Admin;

namespace Server.WebApi
{
    /// <summary>
    /// WebAPI startup configuration
    /// </summary>
    public static class WebApiStartup
    {
        private static WebApplication? _app;
        private static Task? _runTask;

        /// <summary>
        /// Start the WebAPI server
        /// </summary>
        public static void Start()
        {
            if (!Config.WebApiEnabled)
            {
                LogService.Log("WebAPI is disabled in configuration.");
                return;
            }

            try
            {
                // Determine wwwroot path - check multiple locations
                string wwwrootPath = FindWwwrootPath();

                var builder = WebApplication.CreateBuilder(new WebApplicationOptions
                {
                    ContentRootPath = Path.GetDirectoryName(wwwrootPath) ?? Environment.CurrentDirectory,
                    WebRootPath = wwwrootPath
                });

                // Configure Kestrel to listen on specified port
                builder.WebHost.ConfigureKestrel(options =>
                {
                    options.ListenAnyIP(Config.WebApiPort);
                });

                // Add services
                ConfigureServices(builder.Services);

                _app = builder.Build();

                // Configure middleware
                ConfigureMiddleware(_app);

                // Map endpoints
                MapEndpoints(_app);

                // Run in background
                _runTask = Task.Run(async () =>
                {
                    try
                    {
                        LogService.Log($"WebAPI server starting on port {Config.WebApiPort}...");
                        await _app.RunAsync();
                    }
                    catch (Exception ex)
                    {
                        LogService.Log($"WebAPI server error: {ex.Message}");
                    }
                });

                LogService.Log($"WebAPI server started on http://0.0.0.0:{Config.WebApiPort}");
            }
            catch (Exception ex)
            {
                LogService.Log($"Failed to start WebAPI server: {ex.Message}");
            }
        }

        /// <summary>
        /// Stop the WebAPI server
        /// </summary>
        public static async Task StopAsync()
        {
            if (_app != null)
            {
                await _app.StopAsync();
                _app = null;
                LogService.Log("WebAPI server stopped.");
            }
        }

        private static void ConfigureServices(IServiceCollection services)
        {
            // Add CORS
            services.AddCors(options =>
            {
                options.AddPolicy("AllowAll", policy =>
                {
                    policy.AllowAnyOrigin()
                          .AllowAnyMethod()
                          .AllowAnyHeader();
                });
            });

            // Add JWT Authentication
            var key = Encoding.UTF8.GetBytes(Config.WebApiJwtSecret);
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = "ZirconLegendServer",
                        ValidAudience = "ZirconWebUI",
                        IssuerSigningKey = new SymmetricSecurityKey(key),
                        ClockSkew = TimeSpan.Zero
                    };
                });

            services.AddAuthorization();

            // Add singleton services
            services.AddSingleton<JwtHelper>();
            services.AddSingleton<ServerDataService>();
            services.AddSingleton<ConfigService>();
        }

        private static void ConfigureMiddleware(WebApplication app)
        {
            app.UseCors("AllowAll");

            // Serve static files from wwwroot
            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseAuthentication();
            app.UseAuthorization();
        }

        private static void MapEndpoints(WebApplication app)
        {
            // Handle favicon request to avoid 404
            app.MapGet("/favicon.ico", () => Results.NoContent());

            // Map all API endpoints
            AuthEndpoints.Map(app);
            DashboardEndpoints.Map(app);
            PlayerEndpoints.Map(app);
            AccountEndpoints.Map(app);
            CharacterEndpoints.Map(app);
            GameDataEndpoints.Map(app);
            LogEndpoints.Map(app);
            ConfigEndpoints.Map(app);

            // 管理面板 API
            GameDataAdminEndpoints.Map(app);   // 物品/怪物/技能管理
            ConfigAdminEndpoints.Map(app);     // 配置管理
            SystemAdminEndpoints.Map(app);     // GM命令/脚本/数据库/插件/日志/假人
            StreamEndpoints.Map(app);          // SSE 实时数据流
            PlayerAdminEndpoints.Map(app);     // 玩家管理
            AccountAdminEndpoints.Map(app);    // 账号管理
            CharacterAdminEndpoints.Map(app);  // 角色管理
            MovementAdminEndpoints.Map(app);   // 地图连接点管理
            StoreAdminEndpoints.Map(app);        // 商城管理
            GameGoldAdminEndpoints.Map(app);     // 元宝管理

            // 健康检查（无需认证）
            app.MapGet("/health", () => Results.Ok(new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow,
                uptime_seconds = (DateTime.UtcNow - SEnvir.StartTime).TotalSeconds
            }));

            app.MapGet("/health/metrics", () => Results.Ok(new
            {
                status = "healthy",
                server = new
                {
                    uptime = (DateTime.UtcNow - SEnvir.StartTime).TotalSeconds,
                    version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                },
                memory = new
                {
                    gc_heap_mb = GC.GetTotalMemory(false) / (1024 * 1024),
                    gen0 = GC.CollectionCount(0),
                    gen1 = GC.CollectionCount(1),
                    gen2 = GC.CollectionCount(2)
                },
                network = new
                {
                    connections = NetworkService.Connections.Count,
                    dl_bytes_per_sec = NetworkService.DownloadSpeed,
                    ul_bytes_per_sec = NetworkService.UploadSpeed
                },
                players = new { online = SEnvir.Players.Count }
            }));

            // Fallback to index.html for SPA routing
            app.MapFallbackToFile("index.html");
        }

        /// <summary>
        /// Find wwwroot path from multiple possible locations
        /// </summary>
        private static string FindWwwrootPath()
        {
            var possiblePaths = new[]
            {
                // 1. Same directory as executable
                Path.Combine(AppContext.BaseDirectory, "wwwroot"),
                // 2. Server/wwwroot relative to current directory
                Path.Combine(Environment.CurrentDirectory, "Server", "wwwroot"),
                // 3. wwwroot relative to current directory
                Path.Combine(Environment.CurrentDirectory, "wwwroot"),
                // 4. Relative to executable location
                Path.Combine(Path.GetDirectoryName(typeof(WebApiStartup).Assembly.Location) ?? "", "wwwroot")
            };

            foreach (var path in possiblePaths)
            {
                if (Directory.Exists(path))
                {
                    LogService.Log($"Found wwwroot at: {path}");
                    return path;
                }
            }

            // Default fallback
            string defaultPath = Path.Combine(Environment.CurrentDirectory, "wwwroot");
            LogService.Log($"wwwroot not found, using default: {defaultPath}");
            return defaultPath;
        }
    }
}
