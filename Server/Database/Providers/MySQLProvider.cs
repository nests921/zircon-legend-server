using System;
using System.IO;
using System.Threading.Tasks;
using MySqlConnector;
using Server.Envir;

namespace Server.Database.Providers
{
    /// <summary>
    /// MySQL 数据库提供者 — 使用 MySqlConnector 实现 IDatabaseProvider
    /// </summary>
    public sealed class MySQLProvider : IDatabaseProvider
    {
        private MySqlConnection? _connection;
        private readonly string _connectionString;
        private bool _disposed;

        /// <summary>连接字符串（脱敏后）</summary>
        private readonly string _safeConnectionString;

        public string Name { get; }
        public DatabaseType Type => DatabaseType.MySQL;
        public string ConnectionString => _safeConnectionString;
        public bool IsConnected => _connection?.State == System.Data.ConnectionState.Open;
        public long DatabaseSize { get; private set; }

        /// <summary>
        /// 构造 MySQL 提供者
        /// </summary>
        public MySQLProvider(string connectionString, string name = "MySQL-Secondary")
        {
            _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
            Name = name;

            // 脱敏连接字符串（隐藏密码）
            _safeConnectionString = SanitizeConnectionString(connectionString);
        }

        /// <summary>
        /// 建立 MySQL 连接
        /// </summary>
        public async Task<bool> ConnectAsync()
        {
            try
            {
                _connection = new MySqlConnection(_connectionString);
                await _connection.OpenAsync();
                LogService.Log($"[{Name}] MySQL 连接成功");
                return true;
            }
            catch (Exception ex)
            {
                LogService.Log($"[{Name}] MySQL 连接失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 断开 MySQL 连接
        /// </summary>
        public async Task DisconnectAsync()
        {
            if (_connection != null)
            {
                await _connection.CloseAsync();
                await _connection.DisposeAsync();
                _connection = null;
            }
        }

        /// <summary>
        /// 心跳检测 — SELECT 1
        /// </summary>
        public async Task<bool> PingAsync()
        {
            try
            {
                if (_connection?.State != System.Data.ConnectionState.Open)
                    return false;

                using var cmd = _connection.CreateCommand();
                cmd.CommandText = "SELECT 1";
                await cmd.ExecuteScalarAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 保存 — 等待当前事务完成
        /// </summary>
        public Task SaveAsync()
        {
            // MySQLProvider 使用自动提交模式，SaveAsync 作为 checkpoint
            return Task.CompletedTask;
        }

        /// <summary>
        /// 提交事务
        /// </summary>
        public Task CommitAsync()
        {
            // 自动提交模式下无需显式提交
            return Task.CompletedTask;
        }

        /// <summary>
        /// 回滚事务
        /// </summary>
        public Task RollbackAsync()
        {
            // 自动提交模式下无需回滚
            return Task.CompletedTask;
        }

        /// <summary>
        /// 备份 MySQL 数据库 — 使用 mysqldump 或导出表结构
        /// </summary>
        public async Task<string> BackupAsync(string? backupPath = null)
        {
            string targetDir = backupPath ?? Path.Combine(@"./datas/backups/", $"MySQL_Backup_{DateTime.Now:yyyyMMdd_HHmmss}");
            Directory.CreateDirectory(targetDir);

            string dbName = GetDatabaseName();
            if (string.IsNullOrEmpty(dbName))
            {
                LogService.Log($"[{Name}] 无法获取数据库名称，备份跳过");
                return targetDir;
            }

            try
            {
                // 查询所有表名
                var tables = await GetTableNamesAsync();

                foreach (var table in tables)
                {
                    // 导出表结构
                    string schemaFile = Path.Combine(targetDir, $"{table}_schema.sql");
                    string dataFile = Path.Combine(targetDir, $"{table}_data.sql");

                    await ExportTableSchemaAsync(table, schemaFile);
                    await ExportTableDataAsync(table, dataFile);
                }

                LogService.Log($"[{Name}] MySQL 备份完成: {targetDir}, 表数量: {tables.Count}");
            }
            catch (Exception ex)
            {
                LogService.Log($"[{Name}] MySQL 备份失败: {ex.Message}");
            }

            return targetDir;
        }

        /// <summary>
        /// 从备份恢复 MySQL 数据库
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
                var schemaFiles = Directory.GetFiles(backupPath, "*_schema.sql");
                foreach (var schemaFile in schemaFiles)
                {
                    string sql = await File.ReadAllTextAsync(schemaFile);
                    using var cmd = CreateCommand(sql);
                    if (cmd != null)
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                var dataFiles = Directory.GetFiles(backupPath, "*_data.sql");
                foreach (var dataFile in dataFiles)
                {
                    string sql = await File.ReadAllTextAsync(dataFile);
                    using var cmd = CreateCommand(sql);
                    if (cmd != null)
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                }

                LogService.Log($"[{Name}] MySQL 恢复完成: {backupPath}");
                return true;
            }
            catch (Exception ex)
            {
                LogService.Log($"[{Name}] MySQL 恢复失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 获取数据库统计信息
        /// </summary>
        public DatabaseStats GetStats()
        {
            try
            {
                if (_connection?.State != System.Data.ConnectionState.Open)
                {
                    return new DatabaseStats
                    {
                        Type = DatabaseType.MySQL,
                        Name = Name,
                        SizeBytes = 0,
                        Status = "offline"
                    };
                }

                string dbName = GetDatabaseName();
                using var cmd = _connection.CreateCommand();
                cmd.CommandText = $@"
                    SELECT
                        COALESCE(SUM(data_length + index_length), 0) AS size,
                        (SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = @db) AS table_count
                    FROM information_schema.tables
                    WHERE table_schema = @db";
                cmd.Parameters.AddWithValue("@db", dbName);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    long size = reader.GetInt64(0);
                    DatabaseSize = size;

                    return new DatabaseStats
                    {
                        Type = DatabaseType.MySQL,
                        Name = Name,
                        SizeBytes = size,
                        Status = "healthy"
                    };
                }
            }
            catch
            {
                // fallthrough
            }

            return new DatabaseStats
            {
                Type = DatabaseType.MySQL,
                Name = Name,
                SizeBytes = DatabaseSize,
                Status = "degraded"
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _connection?.Close();
            _connection?.Dispose();
            _connection = null;
        }

        #region 辅助方法

        /// <summary>
        /// 从连接字符串中提取数据库名称
        /// </summary>
        private string GetDatabaseName()
        {
            var builder = new MySqlConnectionStringBuilder(_connectionString);
            return builder.Database;
        }

        /// <summary>
        /// 获取数据库中的所有表名
        /// </summary>
        private async Task<System.Collections.Generic.List<string>> GetTableNamesAsync()
        {
            var tables = new System.Collections.Generic.List<string>();
            if (_connection?.State != System.Data.ConnectionState.Open)
                return tables;

            string dbName = GetDatabaseName();
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = @db";
            cmd.Parameters.AddWithValue("@db", dbName);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }

            return tables;
        }

        /// <summary>
        /// 导出表结构（SHOW CREATE TABLE）
        /// </summary>
        private async Task ExportTableSchemaAsync(string tableName, string filePath)
        {
            if (_connection == null) return;
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = $"SHOW CREATE TABLE `{tableName}`";
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                string createSql = reader.GetString(1);
                await File.WriteAllTextAsync(filePath, createSql + ";\n");
            }
        }

        /// <summary>
        /// 导出表数据（SELECT * INTO …）
        /// </summary>
        private async Task ExportTableDataAsync(string tableName, string filePath)
        {
            if (_connection == null) return;
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = $"SELECT * FROM `{tableName}`";
            using var reader = await cmd.ExecuteReaderAsync();

            using var writer = new StreamWriter(filePath);
            int fieldCount = reader.FieldCount;

            while (await reader.ReadAsync())
            {
                var values = new List<string>();
                for (int i = 0; i < fieldCount; i++)
                {
                    if (reader.IsDBNull(i))
                        values.Add("NULL");
                    else
                    {
                        string val = reader.GetValue(i).ToString()?.Replace("'", "''") ?? "";
                        values.Add($"'{val}'");
                    }
                }

                string cols = string.Join(", ", Enumerable.Range(0, fieldCount).Select(i => $"`{reader.GetName(i)}`"));
                await writer.WriteLineAsync($"INSERT INTO `{tableName}` ({cols}) VALUES ({string.Join(", ", values)});");
            }
        }

        /// <summary>
        /// 创建命令（带连接状态校验）
        /// </summary>
        private MySqlCommand? CreateCommand(string sql)
        {
            if (_connection?.State != System.Data.ConnectionState.Open)
                return null;
            return new MySqlCommand(sql, _connection);
        }

        /// <summary>
        /// 脱敏连接字符串 — 隐藏密码部分
        /// </summary>
        private static string SanitizeConnectionString(string cs)
        {
            try
            {
                var builder = new MySqlConnectionStringBuilder(cs);
                builder.Password = "****";
                return builder.ConnectionString;
            }
            catch
            {
                // 如果解析失败，直接返回安全提示
                return "MySQL (password hidden)";
            }
        }

        #endregion
    }
}
