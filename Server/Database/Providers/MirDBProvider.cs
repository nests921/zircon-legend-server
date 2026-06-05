using System;
using System.IO;
using System.Threading.Tasks;
using MirDB;
using Server.Envir;

namespace Server.Database.Providers
{
    /// <summary>
    /// MirDB 提供者 — 包装 MirDB Session，适配 IDatabaseProvider 接口
    /// </summary>
    public sealed class MirDBProvider : IDatabaseProvider
    {
        private readonly Session _session;
        private bool _disposed;

        /// <summary>数据库根目录</summary>
        public string DataRoot { get; }

        /// <summary>备份根目录</summary>
        public string BackupRoot { get; }

        public string Name { get; }
        public DatabaseType Type => DatabaseType.MirDB;
        public string ConnectionString { get; }

        /// <summary>
        /// 当 Session 不为 null 且未释放时视为已连接
        /// </summary>
        public bool IsConnected => _session != null && !_disposed;

        /// <summary>
        /// 计算 System.db + Users.db 的文件大小之和
        /// </summary>
        public long DatabaseSize
        {
            get
            {
                long size = 0;
                string sys = Path.Combine(DataRoot, "System.db");
                string usr = Path.Combine(DataRoot, "Users.db");
                if (File.Exists(sys)) size += new FileInfo(sys).Length;
                if (File.Exists(usr)) size += new FileInfo(usr).Length;
                return size;
            }
        }

        /// <summary>
        /// 使用现有的 MirDB Session 构造提供者
        /// </summary>
        public MirDBProvider(Session session, string name = "MirDB-Primary")
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Name = name;

            // 从 Session 内部推断路径（Session 通过构造函数参数传入 root）
            // 默认路径为 ./datas/Database/
            DataRoot = @"./datas/Database/";
            BackupRoot = @"./datas/Backup/";

            // 连接字符串仅用于标识
            ConnectionString = $"MirDB://{DataRoot}";
        }

        /// <summary>
        /// 使用自定义路径构造（用于备库等场景）
        /// </summary>
        public MirDBProvider(Session session, string name, string dataRoot, string backupRoot)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Name = name;
            DataRoot = dataRoot;
            BackupRoot = backupRoot;
            ConnectionString = $"MirDB://{DataRoot}";
        }

        /// <summary>
        /// 连接 — MirDB Session 已在构造函数中初始化，此处仅验证
        /// </summary>
        public Task<bool> ConnectAsync()
        {
            // Session 在构造时已自动加载，此处返回 true
            return Task.FromResult(true);
        }

        /// <summary>
        /// 断开连接 — MirDB 无真正的断开操作，仅标记状态
        /// </summary>
        public Task DisconnectAsync()
        {
            return Task.CompletedTask;
        }

        /// <summary>
        /// 心跳检测 — 检查数据库文件是否存在
        /// </summary>
        public Task<bool> PingAsync()
        {
            try
            {
                bool sysExists = File.Exists(Path.Combine(DataRoot, "System.db"));
                bool usrExists = File.Exists(Path.Combine(DataRoot, "Users.db"));
                return Task.FromResult(sysExists && usrExists);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        /// <summary>
        /// 保存所有未提交的变更（参照 DatabaseService.Save 的模式）
        /// </summary>
        public Task SaveAsync()
        {
            _session.Save(false);
            return Task.CompletedTask;
        }

        /// <summary>
        /// 提交事务 — 将内存缓冲区写入磁盘
        /// </summary>
        public Task CommitAsync()
        {
            _session.Commit();
            return Task.CompletedTask;
        }

        /// <summary>
        /// 回滚 — MirDB 不支持事务回滚，此方法为空操作
        /// </summary>
        public Task RollbackAsync()
        {
            // MirDB Session 无回滚接口
            return Task.CompletedTask;
        }

        /// <summary>
        /// 备份数据库文件
        /// </summary>
        public async Task<string> BackupAsync(string? backupPath = null)
        {
            string targetDir = backupPath ?? Path.Combine(BackupRoot, "ManualBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(targetDir);

            // 先确保数据已持久化
            _session.Save(false);
            _session.Commit();

            string sysSrc = Path.Combine(DataRoot, "System.db");
            string usrSrc = Path.Combine(DataRoot, "Users.db");

            if (File.Exists(sysSrc))
            {
                string dest = Path.Combine(targetDir, "System.db");
                await CopyFileAsync(sysSrc, dest);
            }

            if (File.Exists(usrSrc))
            {
                string dest = Path.Combine(targetDir, "Users.db");
                await CopyFileAsync(usrSrc, dest);
            }

            LogService.Log($"MirDB 备份完成: {targetDir}");
            return targetDir;
        }

        /// <summary>
        /// 从备份文件恢复数据库
        /// </summary>
        public async Task<bool> RestoreAsync(string backupPath)
        {
            if (!Directory.Exists(backupPath))
            {
                LogService.Log($"恢复失败: 备份目录不存在 {backupPath}");
                return false;
            }

            try
            {
                string sysBak = Path.Combine(backupPath, "System.db");
                string usrBak = Path.Combine(backupPath, "Users.db");

                if (File.Exists(sysBak))
                {
                    string dest = Path.Combine(DataRoot, "System.db");
                    await CopyFileAsync(sysBak, dest);
                }

                if (File.Exists(usrBak))
                {
                    string dest = Path.Combine(DataRoot, "Users.db");
                    await CopyFileAsync(usrBak, dest);
                }

                LogService.Log($"MirDB 恢复完成: {backupPath}");
                return true;
            }
            catch (Exception ex)
            {
                LogService.Log($"MirDB 恢复失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 获取数据库统计信息
        /// </summary>
        public DatabaseStats GetStats()
        {
            int accounts = 0, characters = 0;

            try
            {
                var accountCol = _session.GetCollection<DBModels.AccountInfo>();
                var charCol = _session.GetCollection<DBModels.CharacterInfo>();
                accounts = accountCol.Count;
                characters = charCol.Count;
            }
            catch
            {
                // 集合可能尚未加载
            }

            return new DatabaseStats
            {
                Type = DatabaseType.MirDB,
                Name = Name,
                SizeBytes = DatabaseSize,
                TotalAccounts = accounts,
                TotalCharacters = characters,
                Status = IsConnected ? "healthy" : "offline"
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            // 不释放 _session — 它由 DatabaseService 管理生命周期
        }

        private static async Task CopyFileAsync(string source, string destination)
        {
            using var srcStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            using var dstStream = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true);
            await srcStream.CopyToAsync(dstStream);
        }
    }
}
