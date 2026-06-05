using System;
using System.Threading.Tasks;

namespace Server.Database
{
    /// <summary>
    /// 数据库类型枚举
    /// </summary>
    public enum DatabaseType
    {
        MirDB,
        SQLite,
        MySQL,
        PostgreSQL,
        InMemory
    }

    /// <summary>
    /// 写入模式 —— 控制双写策略
    /// </summary>
    public enum WriteMode
    {
        /// <summary>仅写入主库</summary>
        PrimaryOnly,
        /// <summary>仅写入备库</summary>
        SecondaryOnly,
        /// <summary>同时写入主库和备库</summary>
        DualWrite
    }

    /// <summary>
    /// 读取模式 —— 控制读请求路由
    /// </summary>
    public enum ReadMode
    {
        /// <summary>始终读取主库</summary>
        Primary,
        /// <summary>始终读取备库</summary>
        Secondary,
        /// <summary>轮询主库和备库</summary>
        RoundRobin
    }

    /// <summary>
    /// 数据库统计信息快照
    /// </summary>
    public sealed class DatabaseStats
    {
        /// <summary>数据库类型</summary>
        public DatabaseType Type { get; init; }

        /// <summary>提供者名称</summary>
        public string Name { get; init; } = "";

        /// <summary>数据库占用字节数</summary>
        public long SizeBytes { get; init; }

        /// <summary>账号总数</summary>
        public int TotalAccounts { get; init; }

        /// <summary>角色总数</summary>
        public int TotalCharacters { get; init; }

        /// <summary>运行状态描述 (healthy / degraded / offline)</summary>
        public string Status { get; init; } = "healthy";
    }

    /// <summary>
    /// 数据库提供者抽象接口 —— 用于实现多数据库冗余和故障转移
    /// </summary>
    public interface IDatabaseProvider : IDisposable
    {
        /// <summary>提供者友好名称</summary>
        string Name { get; }

        /// <summary>数据库类型</summary>
        DatabaseType Type { get; }

        /// <summary>连接字符串（脱敏后）</summary>
        string ConnectionString { get; }

        /// <summary>当前是否已连接</summary>
        bool IsConnected { get; }

        /// <summary>数据库文件/存储占用大小（字节）</summary>
        long DatabaseSize { get; }

        /// <summary>建立连接</summary>
        Task<bool> ConnectAsync();

        /// <summary>断开连接</summary>
        Task DisconnectAsync();

        /// <summary>心跳检测 — 返回 true 表示数据库可用</summary>
        Task<bool> PingAsync();

        /// <summary>保存所有未提交的变更</summary>
        Task SaveAsync();

        /// <summary>提交事务</summary>
        Task CommitAsync();

        /// <summary>回滚事务</summary>
        Task RollbackAsync();

        /// <summary>备份数据库，返回备份文件路径</summary>
        Task<string> BackupAsync(string? backupPath = null);

        /// <summary>从备份文件恢复数据库</summary>
        Task<bool> RestoreAsync(string backupPath);

        /// <summary>获取数据库统计信息</summary>
        DatabaseStats GetStats();
    }
}
