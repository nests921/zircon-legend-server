using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using Server.Envir;

namespace Server.Database.Providers
{
    /// <summary>
    /// 内存数据库提供者 — 用于测试和开发环境，数据仅存于内存中
    /// </summary>
    public sealed class InMemoryProvider : IDatabaseProvider
    {
        private readonly ConcurrentDictionary<string, object> _store = new();
        private bool _connected;

        public string Name { get; }
        public DatabaseType Type => DatabaseType.InMemory;
        public string ConnectionString => "memory://localhost";
        public bool IsConnected => _connected;
        public long DatabaseSize
        {
            get
            {
                // 近似估算内存占用
                long estimated = 0;
                foreach (var kv in _store)
                {
                    estimated += System.Text.Encoding.UTF8.GetByteCount(kv.Key ?? "");
                    if (kv.Value is string str)
                        estimated += System.Text.Encoding.UTF8.GetByteCount(str);
                }
                return estimated;
            }
        }

        /// <summary>
        /// 内存中的"账号"计数器
        /// </summary>
        private int _accountCount;

        /// <summary>
        /// 内存中的"角色"计数器
        /// </summary>
        private int _characterCount;

        public InMemoryProvider(string name = "InMemory-Test")
        {
            Name = name;
        }

        public Task<bool> ConnectAsync()
        {
            _connected = true;
            return Task.FromResult(true);
        }

        public Task DisconnectAsync()
        {
            _connected = false;
            return Task.CompletedTask;
        }

        public Task<bool> PingAsync()
        {
            return Task.FromResult(_connected);
        }

        public Task SaveAsync()
        {
            // 内存数据库无需持久化
            return Task.CompletedTask;
        }

        public Task CommitAsync()
        {
            // 内存数据库无需提交
            return Task.CompletedTask;
        }

        public Task RollbackAsync()
        {
            // 内存数据库无需回滚
            return Task.CompletedTask;
        }

        /// <summary>
        /// 备份 — 将内存数据序列化为 JSON 文件
        /// </summary>
        public async Task<string> BackupAsync(string? backupPath = null)
        {
            string targetDir = backupPath ?? Path.Combine(@"./datas/backups/", $"InMemory_Backup_{DateTime.Now:yyyyMMdd_HHmmss}");
            Directory.CreateDirectory(targetDir);

            string filePath = Path.Combine(targetDir, "inmemory_backup.json");
            string json = System.Text.Json.JsonSerializer.Serialize(_store);
            await File.WriteAllTextAsync(filePath, json);

            LogService.Log($"InMemory 备份完成: {filePath}");
            return targetDir;
        }

        /// <summary>
        /// 恢复 — 从 JSON 文件加载数据到内存
        /// </summary>
        public async Task<bool> RestoreAsync(string backupPath)
        {
            string filePath = Path.Combine(backupPath, "inmemory_backup.json");
            if (!File.Exists(filePath))
            {
                LogService.Log($"InMemory 恢复失败: 备份文件不存在 {filePath}");
                return false;
            }

            try
            {
                string json = await File.ReadAllTextAsync(filePath);
                var data = System.Text.Json.JsonSerializer.Deserialize<ConcurrentDictionary<string, object>>(json);
                if (data != null)
                {
                    _store.Clear();
                    foreach (var kv in data)
                        _store[kv.Key] = kv.Value;
                }

                LogService.Log($"InMemory 恢复完成: {backupPath}");
                return true;
            }
            catch (Exception ex)
            {
                LogService.Log($"InMemory 恢复失败: {ex.Message}");
                return false;
            }
        }

        public DatabaseStats GetStats()
        {
            return new DatabaseStats
            {
                Type = DatabaseType.InMemory,
                Name = Name,
                SizeBytes = DatabaseSize,
                TotalAccounts = _accountCount,
                TotalCharacters = _characterCount,
                Status = _connected ? "healthy" : "offline"
            };
        }

        public void Dispose()
        {
            _store.Clear();
            _connected = false;
        }

        /// <summary>
        /// 内存存储的通用读写方法（供测试使用）
        /// </summary>
        public void Set(string key, object value) => _store[key] = value;
        public T? Get<T>(string key) where T : class => _store.TryGetValue(key, out var v) ? v as T : null;

        /// <summary>
        /// 设置统计计数（供测试使用）
        /// </summary>
        public void SetCounts(int accounts, int characters)
        {
            _accountCount = accounts;
            _characterCount = characters;
        }
    }
}
