using System;
using System.Threading;
using System.Threading.Tasks;
using Server.Database.Providers;
using Server.Envir;

namespace Server.Database
{
    /// <summary>
    /// 双写路由器 — 实现 IDatabaseProvider 接口，将读写请求路由到主库和备库
    /// 支持 DualWrite（双写）、PrimaryOnly（仅主库）、SecondaryOnly（仅备库）三种写入模式
    /// 支持 Primary（仅主库读）、Secondary（仅备库读）、RoundRobin（轮询）三种读取模式
    /// 自动故障转移：主库不可用时自动切换到备库读取
    /// </summary>
    public sealed class DualWriteRouter : IDatabaseProvider
    {
        private readonly IDatabaseProvider _primary;
        private readonly IDatabaseProvider _secondary;
        private readonly ReaderWriterLockSlim _lock = new();
        private int _roundRobinCounter;
        private bool _failedOver;
        private bool _disposed;

        /// <summary>当前写入模式</summary>
        public WriteMode CurrentWriteMode { get; set; } = WriteMode.DualWrite;

        /// <summary>当前读取模式</summary>
        public ReadMode CurrentReadMode { get; set; } = ReadMode.Primary;

        /// <summary>是否已自动故障转移到备库</summary>
        public bool IsFailedOver => _failedOver;

        /// <summary>主库提供者</summary>
        public IDatabaseProvider Primary => _primary;

        /// <summary>备库提供者</summary>
        public IDatabaseProvider Secondary => _secondary;

        // ----- IDatabaseProvider 属性委托给主库 -----

        public string Name => $"Router({_primary.Name}+{_secondary.Name})";
        public DatabaseType Type => _primary.Type;
        public string ConnectionString => _primary.ConnectionString;
        public bool IsConnected => _primary.IsConnected || _secondary.IsConnected;
        public long DatabaseSize => _primary.DatabaseSize + _secondary.DatabaseSize;

        /// <summary>
        /// 构造双写路由器
        /// </summary>
        public DualWriteRouter(IDatabaseProvider primary, IDatabaseProvider secondary)
        {
            _primary = primary ?? throw new ArgumentNullException(nameof(primary));
            _secondary = secondary ?? throw new ArgumentNullException(nameof(secondary));
        }

        #region 连接管理

        /// <summary>
        /// 连接主库和备库
        /// </summary>
        public async Task<bool> ConnectAsync()
        {
            bool primaryOk = await _primary.ConnectAsync();
            bool secondaryOk = await _secondary.ConnectAsync();

            if (!primaryOk)
                LogService.Log($"[双写路由] 主库 {_primary.Name} 连接失败");

            if (!secondaryOk)
                LogService.Log($"[双写路由] 备库 {_secondary.Name} 连接失败");

            return primaryOk || secondaryOk;
        }

        /// <summary>
        /// 断开所有连接
        /// </summary>
        public async Task DisconnectAsync()
        {
            await _primary.DisconnectAsync();
            await _secondary.DisconnectAsync();
        }

        #endregion

        #region 心跳与故障检测

        /// <summary>
        /// 心跳检测 — 检测主库可用性，必要时自动切换备库
        /// </summary>
        public async Task<bool> PingAsync()
        {
            bool primaryAlive = await _primary.PingAsync();

            if (primaryAlive)
            {
                if (_failedOver)
                {
                    _failedOver = false;
                    LogService.Log($"[双写路由] 主库 {_primary.Name} 已恢复，切回主库");
                }
                return true;
            }

            // 主库不可用：检查备库
            bool secondaryAlive = await _secondary.PingAsync();

            if (secondaryAlive && !_failedOver)
            {
                _failedOver = true;
                LogService.Log($"[双写路由] 主库 {_primary.Name} 不可用，自动故障转移到备库 {_secondary.Name}");
            }

            return secondaryAlive;
        }

        #endregion

        #region 数据写入

        /// <summary>
        /// 保存 — 根据 WriteMode 选择写入策略
        /// </summary>
        public async Task SaveAsync()
        {
            switch (CurrentWriteMode)
            {
                case WriteMode.PrimaryOnly:
                    await _primary.SaveAsync();
                    break;

                case WriteMode.SecondaryOnly:
                    await _secondary.SaveAsync();
                    break;

                case WriteMode.DualWrite:
                default:
                    // 主库必须写，备库尽力写
                    await _primary.SaveAsync();
                    try
                    {
                        await _secondary.SaveAsync();
                    }
                    catch (Exception ex)
                    {
                        LogService.Log($"[双写路由] 备库写入失败: {ex.Message}");
                    }
                    break;
            }
        }

        /// <summary>
        /// 提交事务
        /// </summary>
        public async Task CommitAsync()
        {
            switch (CurrentWriteMode)
            {
                case WriteMode.PrimaryOnly:
                    await _primary.CommitAsync();
                    break;

                case WriteMode.SecondaryOnly:
                    await _secondary.CommitAsync();
                    break;

                case WriteMode.DualWrite:
                default:
                    await _primary.CommitAsync();
                    try { await _secondary.CommitAsync(); }
                    catch (Exception ex) { LogService.Log($"[双写路由] 备库提交失败: {ex.Message}"); }
                    break;
            }
        }

        /// <summary>
        /// 回滚事务
        /// </summary>
        public async Task RollbackAsync()
        {
            switch (CurrentWriteMode)
            {
                case WriteMode.PrimaryOnly:
                    await _primary.RollbackAsync();
                    break;

                case WriteMode.SecondaryOnly:
                    await _secondary.RollbackAsync();
                    break;

                case WriteMode.DualWrite:
                default:
                    await _primary.RollbackAsync();
                    try { await _secondary.RollbackAsync(); }
                    catch { /* 尽力回滚 */ }
                    break;
            }
        }

        #endregion

        #region 读取路由

        /// <summary>
        /// 获取当前读取目标的提供者
        /// </summary>
        public IDatabaseProvider GetReadProvider()
        {
            _lock.EnterReadLock();
            try
            {
                // 故障转移状态下始终读备库
                if (_failedOver)
                    return _secondary;

                return CurrentReadMode switch
                {
                    ReadMode.Secondary => _secondary,
                    ReadMode.RoundRobin => GetRoundRobinTarget(),
                    _ => _primary
                };
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }

        /// <summary>
        /// 轮询选择读取目标
        /// </summary>
        private IDatabaseProvider GetRoundRobinTarget()
        {
            int val = Interlocked.Increment(ref _roundRobinCounter);
            return val % 2 == 0 ? _primary : _secondary;
        }

        #endregion

        #region 备份与恢复

        /// <summary>
        /// 备份主库和备库
        /// </summary>
        public async Task<string> BackupAsync(string? backupPath = null)
        {
            string primaryPath = await _primary.BackupAsync(backupPath);
            try
            {
                await _secondary.BackupAsync(backupPath);
            }
            catch (Exception ex)
            {
                LogService.Log($"[双写路由] 备库备份失败: {ex.Message}");
            }
            return primaryPath;
        }

        /// <summary>
        /// 恢复主库（备库通过同步恢复）
        /// </summary>
        public Task<bool> RestoreAsync(string backupPath)
        {
            return _primary.RestoreAsync(backupPath);
        }

        #endregion

        #region 统计

        /// <summary>
        /// 获取路由器的聚合统计信息
        /// </summary>
        public DatabaseStats GetStats()
        {
            var primaryStats = _primary.GetStats();
            var secondaryStats = _secondary.GetStats();

            return new DatabaseStats
            {
                Type = DatabaseType.MirDB,
                Name = Name,
                SizeBytes = primaryStats.SizeBytes + secondaryStats.SizeBytes,
                TotalAccounts = primaryStats.TotalAccounts + secondaryStats.TotalAccounts,
                TotalCharacters = primaryStats.TotalCharacters + secondaryStats.TotalCharacters,
                Status = _failedOver ? "degraded (failed over)" :
                         (!_primary.IsConnected ? "degraded" : "healthy")
            };
        }

        #endregion

        #region 同步

        /// <summary>
        /// 从主库同步数据到备库
        /// </summary>
        public async Task<bool> SyncToSecondaryAsync()
        {
            try
            {
                LogService.Log("[双写路由] 开始主 → 备 数据同步...");

                // 先确保主库数据已持久化
                await _primary.SaveAsync();
                await _primary.CommitAsync();

                // 备份主库，然后用备份恢复备库
                string backupPath = await _primary.BackupAsync();
                bool restored = await _secondary.RestoreAsync(backupPath);

                if (restored)
                    LogService.Log("[双写路由] 主 → 备 数据同步完成");
                else
                    LogService.Log("[双写路由] 主 → 备 数据同步失败");

                return restored;
            }
            catch (Exception ex)
            {
                LogService.Log($"[双写路由] 同步异常: {ex.Message}");
                return false;
            }
        }

        #endregion

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _primary.Dispose();
            _secondary.Dispose();
            _lock.Dispose();
        }
    }
}
