# 皓石传奇三 (Zircon Legend Server) 全面优化设计方案

> **日期:** 2026-06-05
> **版本:** v1.0
> **状态:** 设计完成，待审核

---

## 项目背景

皓石传奇三是基于 2019 年吉米版 Zircon 发展而来的传奇3（Mir 3）游戏服务端。当前代码存在以下核心问题：

| 文件 | 行数 | 核心问题 |
|------|------|----------|
| `SEnvir.cs` | ~5,000 | 上帝类：日志+网络+Web+DB+游戏循环+聊天+封禁全部耦合 |
| `PlayerObject.cs` | **21,854** | 最大病灶：战斗/技能/交易/婚姻/宠物/GM命令/公会全部塞一起 |
| `MonsterObject.cs` | ~3,669 | 偏大但职责相对聚焦 |

**游戏循环 `EnvirLoop()` 现状：**
- `while (Started)` 无 sleep 空转，100% 占满单核
- Connection → Player → ActiveObject 串行处理
- ActiveObject 每 tick 仅 1ms 时间片
- DB 保存 `Save()` 阻塞主循环
- 使用旧式 `BeginAcceptTcpClient` APM 模式
- 无对象池，每 tick 大量临时分配

---

## 总体目标

将当前单线程、紧耦合、不可扩展的服务端改造为：

1. **多线程分区架构** — MapZone 按地图并行处理
2. **数据驱动** — 怪物/NPC/技能/物品全部可配置
3. **全端覆盖** — PC/微端/H5/移动端
4. **多服架构** — Login Server + Game Server 集群
5. **Web 管理** — 所有运维操作图形化
6. **高可用** — 双数据库冗余，自动故障转移
7. **丰富玩法** — 阵营/多城堡/英雄/假人/跨服竞技

---

## 十五阶段详细设计

### 阶段 0：基础设施修复

**目标:** 项目可编译、可运行

**动作:**
1. `git submodule update --init --recursive` 获取 `Library/`
2. 下载运营数据 `datas/`（地图、配置）
3. 补充 `wwwroot/`（管理后台静态文件）
4. `dotnet build "Zircon Server.sln"` 确认 0 error

**验收:** `Server.exe` 正常启动，可登录游戏。

---

### 阶段 1：SEnvir.cs 拆分 (5000行 → 8文件)

**方案:** 保持静态类，按职责拆为 8 个文件，每文件 < 500 行。

| 文件 | 行数 | 职责 |
|------|------|------|
| `SEnvir.cs` | ~300 | 核心状态、主循环、Broadcast、ObjectID |
| `LogService.cs` | ~200 | DisplayLogs/ChatLogs/WriteLogsLoop |
| `NetworkService.cs` | ~350 | TcpListener/Accept/Connections/IPBlocks/流量统计 |
| `WebServerService.cs` | ~400 | HttpListener/激活/重置/删除/支付回调 |
| `BlockService.cs` | ~200 | IP封禁/设备封禁/敏感词检测 |
| `ClientUpgradeService.cs` | ~200 | 客户端升级 hash 管理 |
| `RebirthService.cs` | ~150 | 转生标记管理 |
| `DatabaseService.cs` | ~300 | DBCollection/Session/Save/数据清理/StartEnvir |

**关键设计决策:**
- 保持 `static class`（不引入 DI，减少改动面）
- 通过 `internal` 可见性控制访问
- `SEnvir.Now` 由各 MapZone 独立维护（阶段 4）

---

### 阶段 2：PlayerObject.cs 拆分 (21854行 → 12 partial class)

**方案:** 使用 `partial class PlayerObject`，零运行时开销。

| 文件 | 预估行数 | 内容 |
|------|----------|------|
| `Player/PlayerCore.cs` | ~1200 | Process/ProcessAction/生命周期/LevelUp/RefreshStats |
| `Player/PlayerGMCommands.cs` | ~3500 | 所有 `@` 命令处理方法（~35个） |
| `Player/PlayerCombat.cs` | ~2500 | 攻击/技能/伤害/防御/暴击/闪避/生命偷取 |
| `Player/PlayerInventory.cs` | ~2000 | 物品/装备/精炼/强化/宝石/修理/Weight |
| `Player/PlayerTrade.cs` | ~1500 | 玩家交易/AuctionInfo/MailInfo/UserDrop |
| `Player/PlayerNPC.cs` | ~1000 | NPC 交互/对话页/任务检查/传送石 |
| `Player/PlayerChat.cs` | ~800 | Chat/ObserverChat/敏感词 |
| `Player/PlayerSocial.cs` | ~2000 | 组队/好友/行会/GuildInfo/GuildWarInfo |
| `Player/PlayerMarriage.cs` | ~1200 | 婚姻全部功能 |
| `Player/PlayerPet.cs` | ~1500 | Companion/召唤/伙伴属性/命令 |
| `Player/PlayerBuffs.cs` | ~1000 | BuffInfo/Poison/护盾/无敌 |
| `Player/PlayerQuest.cs` | ~1500 | UserQuest/进度/奖励/对话 |

---

### 阶段 3：代码质量提升

**3.1 硬编码消除:**
- `"raphael@gm.gm"` → `Config.SuperAdminEmail`
- 邮件/数据库密码 → 环境变量
- 魔法数字（15, 300, 1000）→ 命名常量

**3.2 中文化变量标准化:**
- Config.cs 中 13 个中文 public 变量 → 英文 PascalCase
- 旧名通过 `[Obsolete]` 保留兼容一个版本

**3.3 空 catch 修复:**
- 3 个空 `catch {}` → 至少 `LogService.Log(ex)`

**3.4 结构化日志:**
- `ConcurrentQueue<string>` → Serilog（Console + File + 按天滚动）

---

### 阶段 4：地图分区并发架构

**核心思路:** 当前所有地图/玩家/怪物在单线程处理 → 按地图分为 MapZone，每个 Zone 独立线程。

**架构:**

```
当前:
  SEnvir 主循环（单线程）
    所有玩家 → 所有怪物 → 所有NPC → DB

目标:
  MapZone 0（Thread-1）     MapZone 1（Thread-2）    MapZone N
    地图A的玩家/怪物/NPC      地图B的...               地图C的...
         │                         │                      │
         └─────────┬───────────────┘                      │
                   │                                      │
         MessageBus（Channel<T>）                          │
           • 跨区传送                                      │
           • 全服喊话                                      │
         AsyncDatabaseWriter（Channel<Action>）             │
           • 批量异步写 DB                                 │
```

**关键类:**
- `MapZone` — 单个分区，独立线程 + SynchronizationContext
- `MapZoneManager` — 分区管理器，Zone 数量 = CPU 核心数 - 1
- `CrossZoneMessage` / `MessageBus` — 跨区通信
- 网络层：`BeginAcceptTcpClient` → `SocketAsyncEventArgs` 池化
- DB：阻塞 Save → `AsyncDatabaseWriter` 队列批量写入

---

### 阶段 5：性能深度优化

**5.1 对象池:**
- `Packet`（网络包）、`List<MapObject>`（视野列表）、`DelayedAction`
- 技术：`ConcurrentBag<T>` + `ArrayPool<byte>.Shared`

**5.2 DelayedAction 值类型化:**
- `class` → `readonly struct`，`object[]` → 3个 int + 1个 object

**5.3 视野更新增量:**
- 当前全量推送 → 脏标记 + 视野 hash 比对，90% tick 不推送

**5.4 怪物 AI 分级:**
- Boss 每 tick，精英每 3 tick，普通每 10 tick，无玩家视野内不处理

---

### 阶段 6：可观测性

**6.1 Serilog 结构化日志:**
- Console + File（按天滚动，保留 30 天）
- Chat 日志单独文件

**6.2 指标端点:**
- `GET /health` — 存活检查
- `GET /health/metrics` — 各 Zone TickRate/在线数/GC/网络流量

**6.3 GameMetrics 类:**
- `TicksPerSecond`, `PacketsPerSecond`, `OnlinePlayers`, `OnlineMonsters`
- `Histogram TickDurationMs`, `SaveDurationMs`
- `GCHeapSize`, `Gen0/Gen2 Collections`

---

### 阶段 7：可扩展性

**7.1 GM 命令注册机制:**
- `[Command("LEVEL", MinLevel = AdminLevel.Observer)]` 属性标注
- `CommandRegistry.ScanAssembly()` 启动时自动扫描
- 新增命令只需加方法+标注，无需改任何其他代码
- 插件 DLL 中的命令自动发现

**7.2 怪物数据驱动:**
- `MonsterBehaviorData` JSON 定义（AI类型/技能/逃跑/呼唤/死亡行为）
- `DataDrivenMonster` 通用类加载 JSON 行为
- 可选 Lua 脚本路径用于高级自定义

**7.3 NPC Lua 脚本:**
- MoonSharp 引擎集成
- 暴露 API：GiveItem/TakeItem/GiveGold/TeleportTo/Say/HasQuest/...
- `FileSystemWatcher` 监听脚本变更 → 自动热加载

**7.4 插件系统:**
- `IPlugin` 接口（Name/Version/Initialize/Shutdown）
- `PluginLoader` 扫描 `./plugins/*.dll`
- 插件可注册：GM命令 + WebAPI端点 + 定时任务 + 自定义功能

---

### 阶段 8：假人系统

**架构:**

```
BotManager（总管）
  ├── BotProfile（画像 JSON）
  │     • 职业分布/等级范围/装备品质/行为权重
  │     • 活动地图/离线时间段/聊天频率
  ├── BotPlayer（运行时，继承 MonsterObject 复用 AI 引擎）
  │     • 6 种行为：Grind/Farm/PK/Idle/Trade/Explore
  │     • 行为切换间隔可配置
  ├── Behavior 模块（策略模式）
  │     • BehaviorGrind — 找怪/攻击/吃药
  │     • BehaviorFarm — 打材料/采药
  │     • BehaviorPK — 假人间模拟 PK
  │     • BehaviorIdle — 安全区挂机/聊天
  │     • BehaviorTrade — 摆摊喊话
  │     • BehaviorExplore — 跑图闲逛
  ├── ChatService（聊天模板）
  │     • 按上下文分类：通用/战斗中/低血量/安全区
  │     • 变量替换：{level}/{name}/{gold}
  └── GM 命令
        • @BOT — 状态统计
        • @BOT_COUNT — 设置数量
        • @BOT_AUTO — 自动调节（跟随真人比例）
        • @BOT_CHAT — 让附近假人说话
```

**性能要点:**
- 假人不维护背包、不写 DB
- 离真人 > 50 格每 30 tick 处理一次
- 聊天模板预加载共享

---

### 阶段 9：多端支持

**9.1 传输抽象层:**
- `ITransportConnection` 接口 — 隐藏 TCP/WebSocket 差异
- `TcpTransportConnection` — 现有 PC 客户端
- `WebSocketTransportConnection` — H5/微端/移动端

**9.2 协议适配:**
- PC/微端：Binary（原格式）
- H5：JSON over WebSocket（camelCase 短键）
- 移动端：Protobuf（省 60-70% 流量）
- 大包 gzip 压缩（> 512 字节自动启用）

**9.3 微端资源服务:**
- 启动时扫描 `./datas/Client/` 生成资源清单（MD5 + 大小 + 优先级）
- HTTP Range 请求支持断点续传
- `GET /micro/predict/{sessionId}` 根据玩家位置预判资源
- 按地图优先级自动排序下载

**9.4 移动端专用:**
- `MobileSessionManager` — Token 机制 3 分钟重连窗口
- `PushNotificationService` — FCM/APNs 离线推送
- 视野裁剪：PC 18格 / H5 12格 / 移动端 10格

**9.5 端对比:**

| 参数 | PC | 微端 | H5 | 移动端 |
|------|-----|------|-----|--------|
| 连接 | TCP :7000 | WS :7100 | WS :7100 | WS :7100 |
| 包格式 | Binary | Binary | JSON+gzip | Protobuf |
| 安装包 | 800MB+ | ~20MB | 0MB | ~50MB |
| 视野 | 18格 | 18格 | 12格 | 10格 |
| 断线恢复 | 无 | 无 | 30s Token | 3min Token |

---

### 阶段 10：多服架构

**架构:**

```
Login Server（账号中心）
  • gRPC 服务
  • 账号认证 + JWT 签发
  • 服列表 + 负载上报
  • 跨服角色搜索

Game Server #1..#N
  • LoginServerConnector（gRPC 客户端）
  • 每 10s 心跳上报（在线/负载/内存/TickRate）
  • 新服推荐（7天内优先）

Redis（消息中间件）
  • 跨服聊天（Pub/Sub: zircon:cs:chat）
  • 跨服竞技场（SortedSet 按战力匹配）
  • 跨服拍卖行（Hash 存储商品）
  • 全局排行榜（SortedSet: zircon:lb:level/combat/...）
  • 跨服角色迁移（数据导出/导入）
```

**跨服功能:**
- 跨服聊天：`CsChatService` 订阅 Redis Pub/Sub
- 跨服竞技场：`CsArenaService` + `ArenaMatcher` + `MirrorPlayer`
- 跨服拍卖行：`CsAuctionHouse` Redis Hash + 资金结算
- 全局排行榜：各服每 5 分钟上报 Top 50
- 角色迁移：导出 JSON → Redis 传输 → 目标服导入

---

### 阶段 11：阵营系统

**核心组件:**
- `FactionDefinition`（JSON）— 名称/颜色/Buff/声望等级/关系矩阵
- `PlayerFactionData`（DB）— 声望/军衔/战功/贡献
- `FactionManager` — 加入/退出/切换/击杀奖励/军衔晋升
- `FactionWar` — 宣战/备战/据点争夺（CapturePoint 占领进度条）/结算
- `FactionTerritory` — 地图所有权/税收加成

**阵营关系:** Allied（同盟）/ Neutral（中立）/ Hostile（敌对）/ AtWar（交战中临时）

**阵营战流程:**
1. 大祭司以上宣战（消耗阵营资金）
2. 30 分钟备战（召集成员）
3. 60 分钟战斗（据点占领积分）
4. 结算（领土变更 + 声望奖励 + 24h 和平期）

---

### 阶段 12：多城堡攻城系统

**核心组件:**
- `CastleDefinition`（JSON）— 城堡名称/地图/城门/城墙/雕像/攻城时间表/税率
- `CastleSiegeManager` — 所有城堡管理 + 自动时间触发
- `CastleSiege` — 单场攻城状态机

**攻城状态机:**

```
Declared → Prepare(30min) → GatePhase(城门) → InnerCityPhase(内城) → PalaceStatue(雕像) → Finished
```

**关键机制:**
- 多城门可破坏（HP 独立）
- 城墙阻挡路径（需击破或绕行）
- 雕像占领进度条（在场人数差决定推进方向）
- 税收系统：行会 70% / 系统 30%
- 多城堡可同时攻城（彼此独立）

---

### 阶段 13：英雄系统

**核心组件:**
- `HeroDefinition`（JSON）— 英雄模板/属性成长/技能池/招募条件
- `HeroInstance`（运行时，继承 MapObject）— 装备/技能/忠诚度/AI 模式
- `HeroManager` — 招募/出战/召回/释放/死亡

**英雄 AI 模式:**
- Follow — 跟随主人 3 格内
- Attack — 攻击主人攻击的目标
- Defend — 攻击攻击主人的怪物
- Auto — 全自主练级（找怪/吃血/吃蓝）

**关键设计:**
- 每个玩家最多 3 个英雄，最多出战 1 个
- 忠诚度影响属性加成倍率（0-100%）
- 英雄死亡降低忠诚度
- 共享主人经验（60%）
- 复用 Monster AI 引擎（移动/寻路/战斗）

---

### 阶段 14：Web 动态管理面板

**架构:**
- 前端：Vue 3 SPA（`wwwroot/admin/`），原生 ES Module，无构建工具
- 后端：ASP.NET Core Minimal API + JWT 鉴权
- 实时：SSE（Server-Sent Events）推送仪表盘数据

**管理模块:**

| 模块 | API 前缀 | 操作 |
|------|----------|------|
| 脚本 | `/api/admin/scripts/*` | 在线编辑器/语法检查/版本历史/恢复/热加载/批量导入导出 |
| 物品 | `/api/admin/items/*` | CRUD/掉落表查询/批量调整掉落率/批量导入 |
| 怪物 | `/api/admin/monsters/*` | CRUD/行为JSON编辑器/刷新点/掉落表 |
| 技能 | `/api/admin/skills/*` | CRUD/升级曲线可视化/批量平衡调整 |
| 地图 | `/api/admin/maps/*` | 列表/属性/连接点/安全区 |
| GM命令 | `/api/admin/commands/*` | 查看/启用禁用/权限调整/使用审计/调用统计 |
| 配置 | `/api/admin/config/*` | 读取/修改/保存/导出/导入 |
| 玩家 | `/api/admin/players/*` | 搜索/详情/封禁/踢下线/修改属性/发送物品 |
| 日志 | `/api/admin/logs/*` | 搜索/过滤/下载/实时流 |
| 仪表盘 | `/api/admin/stream/*` | SSE 实时推送（在线/内存/Tick/各Zone负载） |
| 数据库 | `/api/admin/database/*` | 状态/切换/备份/恢复/同步 |

**安全机制:**
- 所有修改操作记录 `AuditLog`（操作人/IP/操作类型/变更前后数据）
- 超级管理员专属操作独立鉴权

---

### 阶段 15：双数据库冗余

**架构:**

```
DataAccessLayer
  │
  ├── IDatabaseProvider（统一接口）
  │     Connect/Save/Commit/Backup/Restore/Query/Insert/Update/Delete
  │
  ├── MirDBProvider（原生，零性能损失）
  ├── MySQLProvider（新增，真正 async I/O）
  │
  └── DualWriteRouter
        • WriteMode: PrimaryOnly / SecondaryOnly / DualWrite
        • ReadMode: Primary / Secondary / RoundRobin
        • 自动 Ping 故障检测
        • 主库故障自动切备库
```

**GM 命令:**
- `@DB` — 查看数据库状态（当前/大小/账号数/写入模式/可用列表）
- `@DB_SWITCH 编号` — GM 手动切换数据库
- `@DB_SYNC` — 手动同步主库→备库
- `@DB_BACKUP` — 手动备份
- `@DB_MODE dual|primary|secondary` — 设置写入模式

**Web 管理:**
- 数据库状态一览
- 一键切换/GM切换
- 定时自动备份（可配置间隔）
- 备份列表/恢复

---

## 优先级与工作量

| # | 阶段 | 工作量 | 风险 | 前置 |
|---|------|--------|------|------|
| 0 | 基建修复 | 0.5天 | 无 | — |
| 1 | SEnvir 拆分 | 1天 | 低 | 0 |
| 2 | PlayerObject 拆分 | 2天 | 低 | 0 |
| 3 | 代码质量 | 1天 | 低 | 1,2 |
| 4 | 地图分区 | 5天 | 高 | 2 |
| 5 | 性能优化 | 3天 | 中 | 4 |
| 6 | 可观测性 | 1.5天 | 无 | 1 |
| 7 | 可扩展性 | 4天 | 中 | 2 |
| 8 | 假人系统 | 3天 | 低 | 2 |
| 9 | 多端支持 | 5天 | 中 | 4 |
| 10 | 多服架构 | 5天 | 中 | 4,7 |
| 11 | 阵营系统 | 3天 | 中 | — |
| 12 | 多城堡攻城 | 3天 | 中 | — |
| 13 | 英雄系统 | 4天 | 中 | — |
| 14 | Web管理面板 | 5天 | 中 | 7 |
| 15 | 双数据库冗余 | 3天 | 中 | 1 |

**总计 ~49 天**（单兵全职），可并行的阶段能压缩至 ~35 天。

---

## 架构总览图

```
┌─────────────────────────────────────────────────────────────────────┐
│                         Login Server                                │
│              账号中心 | JWT 签发 | 服列表 | 跨服角色                 │
└───────────────────────────┬─────────────────────────────────────────┘
                            │ gRPC
        ┌───────────────────┼───────────────────┐
        ▼                   ▼                   ▼
┌───────────────┐   ┌───────────────┐   ┌───────────────┐
│ GameServer #1 │   │ GameServer #2 │   │ GameServer #N │
│               │   │               │   │               │
│ ┌───────────┐ │   │ ┌───────────┐ │   │ ┌───────────┐ │
│ │ MapZone 0 │ │   │ │ MapZone 0 │ │   │ │ MapZone 0 │ │
│ │ MapZone 1 │ │   │ │ MapZone 1 │ │   │ │ MapZone 1 │ │
│ │ MapZone N │ │   │ │ MapZone N │ │   │ │ MapZone N │ │
│ └───────────┘ │   │ └───────────┘ │   │ └───────────┘ │
│               │   │               │   │               │
│ ┌───────────┐ │   │ ┌───────────┐ │   │ ┌───────────┐ │
│ │ WebAPI    │ │   │ │ WebAPI    │ │   │ │ WebAPI    │ │
│ │ TCP :7000 │ │   │ │ TCP :7000 │ │   │ │ TCP :7000 │ │
│ │ WS  :7100 │ │   │ │ WS  :7100 │ │   │ │ WS  :7100 │ │
│ │ HTTP:7080 │ │   │ │ HTTP:7080 │ │   │ │ HTTP:7080 │ │
│ └───────────┘ │   │ └───────────┘ │   │ └───────────┘ │
└───────┬───────┘   └───────┬───────┘   └───────┬───────┘
        │                   │                   │
        └───────────────────┼───────────────────┘
                            │
                    ┌───────┴───────┐
                    │    Redis      │
                    │  Pub/Sub      │
                    │  SortedSet    │
                    │  Hash         │
                    └───────────────┘
                            │
        ┌───────────────────┼───────────────────┐
        ▼                   ▼                   ▼
┌───────────────┐   ┌───────────────┐   ┌───────────────┐
│  PC 完整客户端 │   │  H5 浏览器     │   │  移动端       │
│  TCP Binary   │   │  WS JSON+gzip │   │  WS Protobuf  │
└───────────────┘   └───────────────┘   └───────────────┘
        │
┌───────┴───────┐
│   微端        │
│   WS Binary   │
│   按需下载    │
└───────────────┘
```

---

## 数据库配置

```ini
[Database]
EnableDualDatabase=true
SecondaryDatabaseConnectionString=Server=192.168.1.100;Port=3306;Database=zircon_backup;User=zircon;Password=xxx
SecondaryDatabaseType=mysql
EnableAutoFailover=true
FailoverCheckIntervalSeconds=30
EnableAutoBackup=true
AutoBackupIntervalHours=6
MaxBackupRetentionDays=30
BackupDirectory=./datas/backups/
DefaultWriteMode=DualWrite
DefaultReadMode=Primary
```

## 多端配置

```ini
[MultiPlatform]
EnableWebSocket=true
WebSocketPort=7100
MaxWebSocketConnections=500
EnableMicroClient=true
MicroClientAssetPath=./datas/Client/
EnableH5Client=false
EnableMobileClient=false
EnablePushNotifications=false
FCMEndpoint=
EnablePacketCompression=true
CompressionThresholdBytes=512
```

## 多服配置

```ini
[MultiServer]
ServerId=1
ServerName=一区·比奇
ServerRegion=华东
LoginServerAddress=http://127.0.0.1:7090
RedisConnectionString=127.0.0.1:6379
EnableCrossServer=true
EnableCrossServerChat=true
EnableCrossServerArena=false
EnableCrossServerAuction=false
EnableGlobalLeaderboard=true
EnableCharacterMigration=false
MaxCharactersPerAccount=3
```

---

## 验收标准

每个阶段完成后独立验证，不依赖后续阶段：

| 阶段 | 验收标准 |
|------|----------|
| 0 | `dotnet build` 0 error，`Server.exe` 可启动 |
| 1 | 每文件 < 500 行，编译通过，功能不变 |
| 2 | 每文件 < 3500 行，编译通过，功能不变 |
| 3 | 0 个硬编码敏感值 / 0 个中文 public 变量 / 0 个空 catch |
| 4 | 4 核机器上 Zone 分布到各核，跨地图传送 < 50ms |
| 5 | GC 暂停 < 5ms/次，1000 怪物同屏不掉 tick |
| 6 | `curl /health/metrics` 可获取实时指标 |
| 7 | 新增 GM 命令仅需加一个方法，新增怪物仅需加 JSON |
| 8 | @BOT_COUNT 100 后可见 100 个假人在各图中活动 |
| 9 | H5 浏览器中可登录并正常游戏 |
| 10 | 两个 GameSvr 登录同一 LoginSvr，跨服聊天互通 |
| 11 | 玩家可加入阵营、通过 PvP 积累声望、参加阵营战 |
| 12 | 周六 20:00 沙巴克攻城自动开始，城门可破坏 |
| 13 | 玩家可招募英雄、装备英雄、英雄可出战辅助战斗 |
| 14 | 浏览器访问 :7080/admin 可管理所有游戏数据 |
| 15 | 主库故障时自动切备库，@DB 可查状态、手动切换 |
