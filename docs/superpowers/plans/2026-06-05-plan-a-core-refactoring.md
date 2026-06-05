# Plan A: 核心重构（阶段 0-3）

> **对于 agentic workers:** 使用 superpowers:subagent-driven-development（推荐）或 superpowers:executing-plans 按任务逐步实施。步骤使用 checkbox (`- [ ]`) 语法追踪。

**目标:** 项目可编译、代码干净、SEnvir 和 PlayerObject 拆分完成、硬编码消除

**架构:** 不改动运行时行为，纯文件拆分 + 静态类重组 + 命名规范化。使用 `partial class` 拆分 PlayerObject，使用 `static class` 拆分 SEnvir。

**技术栈:** C# / .NET 8 / MirDB / Git Submodule

**前置:** 无

---

### 任务 0.1：拉取 Library 子模块

**文件:**
- 无修改（仅 git 操作）

- [ ] **Step 1: 初始化并拉取子模块**

```bash
cd "G:\传奇\传奇3\Server\zircon-legend-server-main"
git submodule update --init --recursive
```

- [ ] **Step 2: 验证 Library 目录非空**

```bash
ls -la Library/
# 预期: 包含 Library.csproj 等文件
```

- [ ] **Step 3: 验证编译**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error
```

---

### 任务 1.0：创建 SEnvir 拆分目标目录

**文件:**
- Create: `Server/Envir/Services/` (目录)

- [ ] **Step 1: 创建服务目录**

```bash
mkdir -p "G:\传奇\传奇3\Server\zircon-legend-server-main\Server\Envir\Services"
```

---

### 任务 1.1：提取 LogService

**文件:**
- Create: `Server/Envir/Services/LogService.cs`
- Modify: `Server/Envir/SEnvir.cs`

- [ ] **Step 1: 创建 LogService.cs**

```csharp
// Server/Envir/Services/LogService.cs
using System.Collections.Concurrent;

namespace Server.Envir
{
    public static class LogService
    {
        public static ConcurrentQueue<string> DisplayLogs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> Logs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> DisplayChatLogs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> ChatLogs { get; set; } = new ConcurrentQueue<string>();
        public static WordsLibrary? SensitiveWords = null;
        
        public static void Log(string log, bool hardLog = true)
        {
            DateTime now = Time.Now.ToLocalTime();
            log = $"[{now:yyyy-MM-dd HH:mm:ss}]: {log}";
            
            if (DisplayLogs.Count < 300)
                DisplayLogs.Enqueue(log);
            
            if (hardLog && Logs.Count < 1000)
                Logs.Enqueue(log);
        }
        
        public static void Log(Exception ex)
        {
            Log(ex.Message);
            if (!string.IsNullOrEmpty(ex.StackTrace))
                Log(ex.StackTrace);
            if (ex.InnerException != null)
                Log(ex.InnerException);
        }
        
        public static void LogChat(string log)
        {
            log = string.Format("[{0:F}]: {1}", Time.Now.ToLocalTime(), log);
            if (DisplayChatLogs.Count < 500)
                DisplayChatLogs.Enqueue(log);
            if (ChatLogs.Count < 1000)
                ChatLogs.Enqueue(log);
        }
    }
}
```

- [ ] **Step 2: 从 SEnvir.cs 中删除对应成员**

从 `SEnvir.cs` 中删除以下代码块（保留原位置留空或加注释标记）：
- `DisplayLogs`, `Logs`, `DisplayChatLogs`, `ChatLogs`, `SensitiveWords` 字段
- `Log(string, bool)`, `Log(Exception)`, `LogChat(string)` 方法

- [ ] **Step 3: 更新所有对 SEnvir.Log() 的引用**

```bash
# 全局替换 SEnvir.Log → LogService.Log（项目范围内）
cd "G:\传奇\传奇3\Server\zircon-legend-server-main"
grep -rn "SEnvir\.Log(" Server/ --include="*.cs" | wc -l
# 记录引用数量，然后批量替换
```

在整个 `Server/` 目录中将 `SEnvir.Log(` 替换为 `LogService.Log(`
在整个 `Server/` 目录中将 `SEnvir.LogChat(` 替换为 `LogService.LogChat(`
在整个 `Server/` 目录中将 `SEnvir.Log(Exception` 替换为 `LogService.Log(Exception`

- [ ] **Step 4: 编译验证**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error
```

- [ ] **Step 5: 提交**

```bash
git add Server/Envir/Services/LogService.cs Server/Envir/SEnvir.cs
git add -A  # 添加所有引用更新
git commit -m "refactor: 提取 LogService 从 SEnvir (阶段1.1)"
```

---

### 任务 1.2：提取 NetworkService

**文件:**
- Create: `Server/Envir/Services/NetworkService.cs`
- Modify: `Server/Envir/SEnvir.cs`

- [ ] **Step 1: 创建 NetworkService.cs**

```csharp
// Server/Envir/Services/NetworkService.cs
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Library.Network;

namespace Server.Envir
{
    public static class NetworkService
    {
        public static List<SConnection> Connections = new List<SConnection>();
        public static ConcurrentQueue<SConnection>? NewConnections;
        public static Dictionary<string, DateTime> IPBlocks { get; } = new Dictionary<string, DateTime>();
        public static Dictionary<string, int> IPCount = new Dictionary<string, int>();
        public static bool NetworkStarted { get; set; }
        
        public static long DBytesSent, DBytesReceived;
        public static long TotalBytesSent, TotalBytesReceived;
        public static long DownloadSpeed, UploadSpeed;
        
        private static TcpListener? _listener, _userCountListener;
        
        public static void Start(bool log = true)
        {
            try
            {
                NewConnections = new ConcurrentQueue<SConnection>();
                
                _listener = new TcpListener(IPAddress.Parse(Config.IPAddress), Config.Port);
                _listener.Start();
                _listener.BeginAcceptTcpClient(Connection, null);
                
                _userCountListener = new TcpListener(IPAddress.Parse(Config.IPAddress), Config.UserCountPort);
                _userCountListener.Start();
                _userCountListener.BeginAcceptTcpClient(CountConnection, null);
                
                NetworkStarted = true;
                if (log) LogService.Log("网络已启动.");
            }
            catch (Exception ex)
            {
                NetworkStarted = false;
                LogService.Log(ex);
            }
        }
        
        public static void Stop(bool log = true)
        {
            TcpListener? expiredListener = _listener;
            TcpListener? expiredUserListener = _userCountListener;
            
            _listener = null;
            _userCountListener = null;
            
            expiredListener?.Stop();
            expiredUserListener?.Stop();
            NewConnections = null;
            
            try
            {
                Packet p = new G.Disconnect { Reason = DisconnectReason.ServerClosing };
                for (int i = Connections.Count - 1; i >= 0; i--)
                    Connections[i].SendDisconnect(p);
                Thread.Sleep(2000);
            }
            catch (Exception ex)
            {
                LogService.Log(ex);
            }
            
            if (log) LogService.Log("网络已停止.");
        }
        
        private static void Connection(IAsyncResult result)
        {
            try
            {
                if (_listener == null || !_listener.Server.IsBound) return;
                
                TcpClient client = _listener.EndAcceptTcpClient(result);
                string ipAddress;
                NetworkStream stream = client.GetStream();
                
                if (stream.DataAvailable)
                {
                    StreamReader reader = new(stream);
                    string? line = reader.ReadLine();
                    
                    if (line != null && line.StartsWith("PROXY"))
                    {
                        string[] parts = line.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 6 && parts[0] == "PROXY" && !string.IsNullOrEmpty(parts[2]))
                            ipAddress = parts[2];
                        else
                            ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];
                    }
                    else
                        ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];
                }
                else
                    ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];
                
                DateTime banDate;
                if (!IPBlocks.TryGetValue(ipAddress, out banDate) || banDate < SEnvir.Now)
                {
                    SConnection conn = new SConnection(client, ipAddress);
                    if (conn.Connected)
                        NewConnections!.Enqueue(conn);
                }
                else
                    LogService.Log($"IP黑名单尝试连接：IP={ipAddress} 到期={banDate.ToLocalTime()}");
            }
            catch (Exception ex)
            {
                LogService.Log(ex);
            }
            finally
            {
                ContinueListen();
            }
        }
        
        private static void ContinueListen()
        {
            while (NewConnections?.Count >= 15)
                Thread.Sleep(1);
            if (_listener != null && _listener.Server.IsBound)
                _listener.BeginAcceptTcpClient(Connection, null);
        }
        
        private static void CountConnection(IAsyncResult result)
        {
            try
            {
                if (_userCountListener == null || !_userCountListener.Server.IsBound) return;
                TcpClient client = _userCountListener.EndAcceptTcpClient(result);
                byte[] data = Encoding.ASCII.GetBytes(string.Format("c;/Zircon/{0}/;", Connections.Count));
                client.Client.BeginSend(data, 0, data.Length, SocketFlags.None, CountConnectionEnd, client);
            }
            catch { /* Dispose 可能抛异常，忽略 */ }
            finally
            {
                if (_userCountListener != null && _userCountListener.Server.IsBound)
                    _userCountListener.BeginAcceptTcpClient(CountConnection, null);
            }
        }
        
        private static void CountConnectionEnd(IAsyncResult result)
        {
            try
            {
                TcpClient? client = result.AsyncState as TcpClient;
                if (client == null) return;
                client.Client.EndSend(result);
                client.Client.Dispose();
            }
            catch { /* Dispose 可能抛异常，忽略 */ }
        }
    }
}
```

- [ ] **Step 2: 批量替换 SEnvir 中的网络相关成员**

在 `Server/` 目录中执行替换：
- `SEnvir.Connections` → `NetworkService.Connections`
- `SEnvir.NewConnections` → `NetworkService.NewConnections`
- `SEnvir.IPBlocks` → `NetworkService.IPBlocks`
- `SEnvir.IPCount` → `NetworkService.IPCount`
- `SEnvir.NetworkStarted` → `NetworkService.NetworkStarted`
- `SEnvir.DBytessSent` → `NetworkService.DBytessSent`
- `SEnvir.DBytessReceived` → `NetworkService.DBytessReceived`
- `SEnvir.TotalBytesSent` → `NetworkService.TotalBytesSent`
- `SEnvir.TotalBytesReceived` → `NetworkService.TotalBytesReceived`
- `SEnvir.DownloadSpeed` → `NetworkService.DownloadSpeed`
- `SEnvir.UploadSpeed` → `NetworkService.UploadSpeed`
- `StartNetwork(` → `NetworkService.Start(`
- `StopNetwork(` → `NetworkService.Stop(`

- [ ] **Step 3: 从 SEnvir.cs 删除已迁移的网络代码**

- [ ] **Step 4: 编译验证**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error
```

- [ ] **Step 5: 提交**

```bash
git add -A
git commit -m "refactor: 提取 NetworkService 从 SEnvir (阶段1.2)"
```

---

### 任务 1.3：提取 WebServerService

**文件:**
- Create: `Server/Envir/Services/WebServerService.cs`
- Modify: `Server/Envir/SEnvir.cs`

- [ ] **Step 1: 创建 WebServerService.cs**

将 `SEnvir.cs` 中以下成员迁入新文件：
- 常量: `ActivationCommand`, `ResetCommand`, `DeleteCommand`, `ActivationKey`, `ResetKey`, `DeleteKey`, `Completed`
- 字段: `WebListener`, `BuyListener`, `IPNListener`, `Messages`, `PaymentList`, `HandledPayments`, `GoldTable`
- 属性: `WebServerStarted`
- 方法: `StartWebServer`, `StopWebServer`, `WebConnection`, `Activation`, `ResetPassword`, `DeleteAccount`, `BuyConnection`, `IPNConnection`

```csharp
// Server/Envir/Services/WebServerService.cs
namespace Server.Envir
{
    public static class WebServerService
    {
        public static bool WebServerStarted { get; set; }
        public static ConcurrentQueue<IPNMessage> Messages = new ConcurrentQueue<IPNMessage>();
        public static List<IPNMessage> PaymentList = new List<IPNMessage>(), HandledPayments = new List<IPNMessage>();
        
        private static HttpListener? WebListener;
        private static HttpListener? BuyListener, IPNListener;
        private static Dictionary<decimal, int> GoldTable = new Dictionary<decimal, int> { /* ... */ };
        
        private const string ActivationCommand = "Activation", ResetCommand = "Reset", DeleteCommand = "Delete";
        private const string ActivationKey = "ActivationKey", ResetKey = "ResetKey", DeleteKey = "DeleteKey";
        private const string Completed = "Completed";
        
        public static void Start(bool log = true) { /* 从 SEnvir.StartWebServer 迁移 */ }
        public static void Stop(bool log = true) { /* 从 SEnvir.StopWebServer 迁移 */ }
        private static void WebConnection(IAsyncResult result) { /* 迁移 */ }
        private static void Activation(HttpListenerContext context) { /* 迁移 */ }
        private static void ResetPassword(HttpListenerContext context) { /* 迁移 */ }
        private static void DeleteAccount(HttpListenerContext context) { /* 迁移 */ }
        private static void BuyConnection(IAsyncResult result) { /* 迁移 */ }
        private static void IPNConnection(IAsyncResult result) { /* 迁移 */ }
    }
}
```

（注：`...` 处的内容从 SEnvir.cs 完整复制，此处为简洁省略。实际实施时需完整迁移。）

- [ ] **Step 2: 替换引用 + 从 SEnvir.cs 删除已迁移代码**

- [ ] **Step 3: 编译验证**

```bash
dotnet build "Zircon Server.sln"
```

---

### 任务 1.4：提取 BlockService

**文件:**
- Create: `Server/Envir/Services/BlockService.cs`
- Modify: `Server/Envir/SEnvir.cs`

- [ ] **Step 1: 创建 BlockService.cs**

```csharp
// Server/Envir/Services/BlockService.cs
namespace Server.Envir
{
    public static class BlockService
    {
        private static readonly Dictionary<string, TagBlockInfo> dictDeviceBlock = new();
        
        private struct TagBlockInfo
        {
            public DateTime BlockTime;
            public string Season;
        }
        
        public static void LoadBlock()
        {
            dictDeviceBlock.Clear();
            try
            {
                using var stream = new StreamReader(@"./datas/block_devices.txt");
                // ... 从 SEnvir.LoadBlock() 完整迁移
            }
            catch (Exception ex)
            {
                LogService.Log($"加载设备封禁列表异常: {ex.Message}");
            }
        }
        
        public static bool IsDeviceBlocked(string deviceId, out DateTime blockUntil)
        {
            // ... 检查逻辑
        }
        
        public static void SaveBlock()
        {
            // ... 从 SEnvir 迁移
        }
    }
}
```

- [ ] **Step 2: 更新 SEnvir.LoadBlock() 调用为 BlockService.LoadBlock()**

- [ ] **Step 3: 编译验证 + 提交**

---

### 任务 1.5：提取 ClientUpgradeService

**文件:**
- Create: `Server/Envir/Services/ClientUpgradeService.cs`

- [ ] **Step 1: 创建 ClientUpgradeService.cs**

将所有客户端升级相关代码（`ClientFileHash`, `SupportClientUpgrade`, `LoadClientHash`, `LoadDirHash`, `SaveHashFile`）从 SEnvir.cs 迁移到新文件。

- [ ] **Step 2: 替换引用 + 编译验证 + 提交**

---

### 任务 1.6：提取 RebirthService

**文件:**
- Create: `Server/Envir/Services/RebirthService.cs`

- [ ] **Step 1: 创建 RebirthService.cs**

将转生相关代码（`s_RebirthInfoList`, `TagRebirthInfo`, `LoadRebirthInfo`）迁移到新文件。

- [ ] **Step 2: 替换引用 + 编译验证 + 提交**

---

### 任务 1.7：提取 DatabaseService

**文件:**
- Create: `Server/Envir/Services/DatabaseService.cs`

- [ ] **Step 1: 创建 DatabaseService.cs**

```csharp
// Server/Envir/Services/DatabaseService.cs
namespace Server.Envir
{
    public static class DatabaseService
    {
        // 全部 DBCollection<> 字段
        public static DBCollection<MapInfo> MapInfoList;
        public static DBCollection<ItemInfo> ItemInfoList;
        public static DBCollection<AccountInfo> AccountInfoList;
        public static DBCollection<CharacterInfo> CharacterInfoList;
        // ... 其余 ~40 个 DBCollection
        
        private static Session? Session;
        public static bool Saving { get; private set; }
        
        public static void Load(Session session) { /* 从 SEnvir.StartEnvir 迁移数据库部分 */ }
        public static void Save() { /* 从 SEnvir.Save() 迁移 */ }
        private static void CommitChanges(object data) { /* 迁移 */ }
        public static void WriteLogsLoop() { /* 迁移 */ }
        private static void WriteLogs() { /* 迁移 */ }
    }
}
```

- [ ] **Step 2: 全局替换 DBCollection 引用**

在整个 `Server/` 目录中：
- `SEnvir.MapInfoList` → `DatabaseService.MapInfoList`
- `SEnvir.ItemInfoList` → `DatabaseService.ItemInfoList`
- ... 所有 ~45 个 DBCollection

- [ ] **Step 3: 编译验证**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error
```

- [ ] **Step 4: 提交**

---

### 任务 2.0：创建 PlayerObject 拆分目录

**文件:**
- Create: `Server/Models/Player/` (目录)

```bash
mkdir -p "G:\传奇\传奇3\Server\zircon-legend-server-main\Server\Models\Player"
```

---

### 任务 2.1：拆分 PlayerCore

**文件:**
- Create: `Server/Models/Player/PlayerCore.cs`
- Modify: `Server/Models/PlayerObject.cs`

- [ ] **Step 1: 创建 PlayerCore.cs**

```csharp
// Server/Models/Player/PlayerCore.cs
namespace Zircon.Server.Models
{
    public sealed partial class PlayerObject
    {
        // 从 PlayerObject.cs 剪切以下方法到此文件：
        // Process(), ProcessAction(), ProcessTorch(), ProcessRegen()
        // ProcessAutoPotion(), ProcessItemExpire(), ProcessNameColour()
        // StartGame(), StopGame(), CleanUp(), DeActivate()
        // LevelUp(), RefreshStats(), AddBaseStats(), RefreshWeight()
        // AssignHermit(), AddAllObjects(), RemoveAllObjects()
        // AddObject(), RemoveObject(), AddNearBy(), RemoveNearBy()
        // AddDataObject(), RemoveDataObject()
        // 以及属性: SwatchOnlineChanged, AutoTime, setConfArr, AutoFights
    }
}
```

- [ ] **Step 2: 从 PlayerObject.cs 中剪切对应代码**

剪切（非复制）上述方法到新文件。PlayerObject.cs 保留：
- 属性定义（Name/Level/CurrentLocation/Gender/Class/CurrentHP/CurrentMP 等）
- AttackMode/PetMode 属性
- 核心字段（Character/Connection）
- 构造函数

- [ ] **Step 3: 编译验证**

```bash
dotnet build "Zircon Server.sln"
```

---

### 任务 2.2 - 2.12：拆分剩余 11 个 partial class

对以下每个文件，重复"创建新文件 → 剪切方法 → 编译验证"三步：

| 任务 | 文件 | 迁入方法 |
|------|------|----------|
| 2.2 | `Player/PlayerGMCommands.cs` | ~35 个 @命令处理方法（ChangeLevel, Recall, OnlineInfo, Make, MemoryCount 等） |
| 2.3 | `Player/PlayerCombat.cs` | 攻击/技能/伤害/防御/暴击/闪避/元素伤害/生命偷取/复活相关方法 |
| 2.4 | `Player/PlayerInventory.cs` | 物品拾取/丢弃/使用/装备/精炼/强化/宝石/修理相关方法 |
| 2.5 | `Player/PlayerTrade.cs` | 玩家交易/AuctionInfo/MailInfo/UserDrop 相关方法 |
| 2.6 | `Player/PlayerNPC.cs` | NPC 交互/对话页/任务检查/传送石相关方法 |
| 2.7 | `Player/PlayerChat.cs` | Chat/ObserverChat/敏感词/喊话/私聊 |
| 2.8 | `Player/PlayerSocial.cs` | 组队/好友/行会/GuildInfo/GuildWarInfo |
| 2.9 | `Player/PlayerMarriage.cs` | MarriageRequest/Join/Leave/MakeRing/Teleport/RemoveRing |
| 2.10 | `Player/PlayerPet.cs` | CompanionUnlock/Adopt/Retrieve/Store/Spawn |
| 2.11 | `Player/PlayerBuffs.cs` | BuffInfo 管理/Poison/护盾/无敌 |
| 2.12 | `Player/PlayerQuest.cs` | UserQuest/任务进度/奖励/对话 |

每个子任务完成后执行：
```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error
git add Server/Models/Player/ Server/Models/PlayerObject.cs
git commit -m "refactor: 拆分 PlayerObject - <模块名> (阶段2.X)"
```

---

### 任务 3.1：消除硬编码

**文件:**
- Modify: `Server/Envir/SEnvir.cs`
- Modify: `Server/Envir/Config.cs`
- Modify: `Server/Models/Player/PlayerCore.cs`（原 PlayerObject.cs 中的 StartGame）

- [ ] **Step 1: SuperAdmin 邮件从硬编码迁移到 Config**

```csharp
// SEnvir.cs — 删除:
// public const string SuperAdmin = "raphael@gm.gm";

// Config.cs — 添加:
public string SuperAdminEmail { get; init; } = "raphael@gm.gm";
```

- [ ] **Step 2: 替换所有 `"raphael@gm.gm"` 硬编码引用**

搜索并替换：
```bash
grep -rn "raphael@gm.gm" Server/ --include="*.cs"
# 将每处替换为 Config.SuperAdminEmail
```

- [ ] **Step 3: 密码从 Config 迁移到环境变量**

```csharp
// Config.cs 构造函数中:
MasterPassword = Environment.GetEnvironmentVariable("ZIRCON_MASTER_PASSWORD") ?? "REDACTED";
MailPassword = Environment.GetEnvironmentVariable("ZIRCON_MAIL_PASSWORD") ?? "";
```

- [ ] **Step 4: 魔法数字提取为命名常量**

```csharp
// SEnvir.cs 顶部添加:
public static class Constants
{
    public const int MaxNewConnectionQueue = 15;
    public const int MaxDisplayLogs = 300;
    public const int MaxFileLogs = 1000;
    public const int MetricsIntervalSeconds = 1;
    public const int LogWriteIntervalSeconds = 10;
}
```

替换 `NewConnections?.Count >= 15` → `NewConnections?.Count >= Constants.MaxNewConnectionQueue`
替换 `DisplayLogs.Count < 300` → `DisplayLogs.Count < Constants.MaxDisplayLogs`
替换 `Logs.Count < 1000` → `Logs.Count < Constants.MaxFileLogs`

- [ ] **Step 5: 编译验证 + 提交**

---

### 任务 3.2：中文化变量标准化

**文件:**
- Modify: `Server/Envir/Config.cs`

- [ ] **Step 1: 为所有中文变量添加英文别名 + [Obsolete] 标记**

```csharp
// Config.cs
public class Config
{
    // 技能
    [Obsolete("使用 SkillBaseExperience", false)]
    public int 技能初级阶段基础经验 { get => SkillBaseExperience; set => SkillBaseExperience = value; }
    public int SkillBaseExperience = 3;
    
    [Obsolete("使用 SkillLowLevelExpMultiplier", false)]
    public int 技能低等级经验倍率 { get => SkillLowLevelExpMultiplier; set => SkillLowLevelExpMultiplier = value; }
    public int SkillLowLevelExpMultiplier = 0;
    
    [Obsolete("使用 MaxSkillLevel", false)]
    public int 技能最高等级 { get => MaxSkillLevel; set => MaxSkillLevel = value; }
    public int MaxSkillLevel = 3;
    
    // 武器
    [Obsolete("使用 WeaponResetCooldownMinutes", false)]
    public int 武器重置等待分钟 { get => WeaponResetCooldownMinutes; set => WeaponResetCooldownMinutes = value; }
    public int WeaponResetCooldownMinutes;
    
    [Obsolete("使用 WeaponResetCooldownMinutes", false)]
    public int 武器重置冷却分钟 { get => WeaponResetCooldownMinutes; set => WeaponResetCooldownMinutes = value; }
    // 注意: 合并重复语义的配置项
    
    [Obsolete("使用 MaxWeaponRefineLevel", false)]
    public int 武器最高精炼等级 { get => MaxWeaponRefineLevel; set => MaxWeaponRefineLevel = value; }
    public int MaxWeaponRefineLevel;
    
    [Obsolete("使用 WeaponRefineDegradePerQuality", false)]
    public int 武器品质每低一档降低精炼上限 { get => WeaponRefineDegradePerQuality; set => WeaponRefineDegradePerQuality = value; }
    public int WeaponRefineDegradePerQuality = 3;
    
    [Obsolete("使用 WeaponResetStatRetentionRatio", false)]
    public int 武器重置时每多少点属性保留一点 { get => WeaponResetStatRetentionRatio; set => WeaponResetStatRetentionRatio = value; }
    public int WeaponResetStatRetentionRatio = 10;
    
    // 挖矿
    [Obsolete("使用 MinBlackIronPurity", false)]
    public int 挖出的黑铁矿最小纯度 { get => MinBlackIronPurity; set => MinBlackIronPurity = value; }
    public int MinBlackIronPurity = 25;
    
    [Obsolete("使用 MaxBlackIronPurity", false)]
    public int 挖出的黑铁矿最大纯度 { get => MaxBlackIronPurity; set => MaxBlackIronPurity = value; }
    public int MaxBlackIronPurity;
    
    // 数据
    [Obsolete("使用 DataCleanupIntervalMinutes", false)]
    public int 数据清理间隔分钟 { get => DataCleanupIntervalMinutes; set => DataCleanupIntervalMinutes = value; }
    public int DataCleanupIntervalMinutes = 0;
    
    // 敏感词
    [Obsolete("使用 MaxSensitiveWordSkipChars", false)]
    public int 判断敏感词最大跳几个字符 { get => MaxSensitiveWordSkipChars; set => MaxSensitiveWordSkipChars = value; }
    public int MaxSensitiveWordSkipChars = 2;
    
    // 宠物
    [Obsolete("使用 PetChaseDistanceLimit", false)]
    public int 宠物不追击距离玩家多少格以外的敌人 { get => PetChaseDistanceLimit; set => PetChaseDistanceLimit = value; }
    public int PetChaseDistanceLimit = 10;
}
```

- [ ] **Step 2: 将 project 内部的引用逐步替换为英文名**

在 `Server/` 目录内搜索中文变量引用并替换为新英文名：
```bash
grep -rn "技能初级阶段基础经验" Server/ --include="*.cs"
# 替换: Config.技能初级阶段基础经验 → Config.SkillBaseExperience
```

- [ ] **Step 3: 编译验证（[Obsolete] 会产生 warning，确认无 error）**

```bash
dotnet build "Zircon Server.sln"
# 预期: 0 error, 若干 CS0618 warning
```

- [ ] **Step 4: 提交**

---

### 任务 3.3：空 catch 修复

**文件:**
- Modify: `Server/Envir/Services/NetworkService.cs`

- [ ] **Step 1: 修复 CountConnection 的空 catch**

将：
```csharp
catch {}
```
改为：
```csharp
catch (Exception ex)
{
    LogService.Log($"在线统计连接异常（可忽略）: {ex.Message}");
}
```

- [ ] **Step 2: 修复 CountConnectionEnd 的空 catch**

将：
```csharp
catch {}
```
改为：
```csharp
catch (Exception ex)
{
    // Dispose 操作通常不会失败，记录后忽略
    if (ex is not ObjectDisposedException)
        LogService.Log($"在线统计连接关闭异常: {ex.Message}");
}
```

- [ ] **Step 3: 编译验证 + 提交**

---

### 任务 3.4：最终验证

- [ ] **Step 1: 完整编译**

```bash
cd "G:\传奇\传奇3\Server\zircon-legend-server-main"
dotnet build "Zircon Server.sln"
# 预期: 0 error
```

- [ ] **Step 2: 确认文件行数符合目标**

```bash
wc -l Server/Envir/SEnvir.cs
# 预期: < 500 行

wc -l Server/Envir/Services/*.cs
# 预期: 每文件 < 500 行

wc -l Server/Models/PlayerObject.cs
# 预期: < 2000 行

wc -l Server/Models/Player/*.cs
# 预期: 每文件 < 3500 行
```

- [ ] **Step 3: 确认 0 个中文 public 变量名（排除 [Obsolete]）**

```bash
grep -rP "public\s+\w+\s+[一-鿿]" Server/ --include="*.cs"
# 预期: 无输出（除 Config.cs 中的 [Obsolete] 标记行）
```

- [ ] **Step 4: 提交**

```bash
git add -A
git commit -m "refactor: 完成阶段0-3核心重构 - SEnvir拆分/PlayerObject拆分/代码质量"
```

---

## Plan A 完成标准

- [x] 项目可编译（0 error）
- [x] SEnvir.cs < 500 行
- [x] PlayerObject.cs < 2000 行
- [x] 8 个服务类 < 500 行
- [x] 12 个 Player partial class < 3500 行
- [x] 0 个硬编码敏感值
- [x] 0 个中文 public 变量名
- [x] 0 个空 catch 块
- [x] 所有配置项有英文名

**总工作量:** ~4.5 天

---

**Plan A 结束。通过后进入 Plan B（阶段 4-6）：架构升级 + 性能 + 可观测性。**
