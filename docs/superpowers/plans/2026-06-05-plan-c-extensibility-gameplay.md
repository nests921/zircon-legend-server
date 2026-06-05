# Plan C: 可扩展性 + 游戏系统（阶段 7-8, 11-13）

> **对于 agentic workers:** 使用 superpowers:subagent-driven-development 或 superpowers:executing-plans 按任务逐步实施。

**目标:** GM命令注册机制、怪物数据驱动、Lua NPC脚本、插件系统、热重载、假人系统、阵营系统、多城堡攻城、英雄系统

**架构:** 五阶段可并行开发（7∥8∥11∥12∥13），各自独立，最后合并集成。

**技术栈:** C# / .NET 8 / MoonSharp (Lua) / System.Text.Json / FileSystemWatcher

**前置:** Plan A 完成（阶段2的 PlayerObject 拆分是 GM 命令迁移的前提）

---

## 子计划 C1：可扩展性（阶段 7）

### 任务 7.1：GM 命令注册机制

**文件:**
- Create: `Server/Commands/CommandAttribute.cs`
- Create: `Server/Commands/CommandRegistry.cs`
- Create: `Server/Commands/BuiltInCommands.cs`
- Modify: `Server/Models/Player/PlayerGMCommands.cs`（原有命令迁移到此）

- [ ] **Step 1: 创建 CommandAttribute**

```csharp
// Server/Commands/CommandAttribute.cs
namespace Server.Commands
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class CommandAttribute : Attribute
    {
        public string Name { get; }
        public AdminLevel MinLevel { get; init; } = AdminLevel.Observer;
        public bool RequireGM { get; init; } = true;
        public string Description { get; init; } = "";
        public string Usage { get; init; } = "";

        public CommandAttribute(string name) => Name = name;
    }

    public enum AdminLevel
    {
        Observer = 1,
        Operator = 2,
        Admin = 3,
        SuperAdmin = 4
    }
}
```

- [ ] **Step 2: 创建 CommandRegistry**

```csharp
// Server/Commands/CommandRegistry.cs
using System.Reflection;

namespace Server.Commands
{
    public static class CommandRegistry
    {
        private static readonly Dictionary<string, CommandEntry> _commands = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _disabled = new(StringComparer.OrdinalIgnoreCase);

        public static void ScanAssembly(Assembly assembly)
        {
            foreach (var type in assembly.GetTypes())
            {
                foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var attr = method.GetCustomAttribute<CommandAttribute>();
                    if (attr == null) continue;

                    _commands[attr.Name] = new CommandEntry
                    {
                        Name = attr.Name,
                        MinLevel = attr.MinLevel,
                        RequireGM = attr.RequireGM,
                        Description = attr.Description,
                        Usage = attr.Usage,
                        Handler = method,
                        Source = type
                    };

                    LogService.Log($"注册GM命令: @{attr.Name} (Lv.{attr.MinLevel})");
                }
            }
        }

        public static bool TryExecute(PlayerObject player, string rawText)
        {
            if (!rawText.StartsWith('@')) return false;
            var parts = rawText[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;

            string cmd = parts[0];
            if (!_commands.TryGetValue(cmd, out var entry)) return false;
            if (_disabled.Contains(cmd)) return false;
            if (player.Account.AdminLevel < entry.MinLevel) return false;
            if (entry.RequireGM && !player.IsGM) return false;

            try
            {
                string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();
                entry.Handler.Invoke(null, new object[] { player, args });
            }
            catch (Exception ex)
            {
                LogService.Log(ex);
                player.Enqueue(new S.Chat { Message = $"命令异常: {ex.Message}", Type = ChatType.System });
            }
            return true;
        }

        public static void Disable(string name) => _disabled.Add(name);
        public static void Enable(string name) => _disabled.Remove(name);
        public static bool IsDisabled(string name) => _disabled.Contains(name);
        public static CommandEntry? GetCommand(string name) => _commands.GetValueOrDefault(name);
        public static IEnumerable<CommandEntry> GetAllCommands() => _commands.Values;

        public sealed class CommandEntry
        {
            public string Name = "";
            public AdminLevel MinLevel;
            public bool RequireGM;
            public string Description = "";
            public string Usage = "";
            public MethodInfo Handler = null!;
            public Type Source = null!;
        }
    }
}
```

- [ ] **Step 3: 迁移现有 GM 命令到 BuiltInCommands**

```csharp
// Server/Commands/BuiltInCommands.cs
namespace Server.Commands
{
    public static class BuiltInCommands
    {
        [Command("LEVEL", MinLevel = AdminLevel.Observer, RequireGM = true,
            Description = "调整角色等级", Usage = "@LEVEL [角色名] 等级")]
        public static void CmdLevel(PlayerObject player, string[] args)
        {
            // 从 PlayerGMCommands.cs 迁移现有逻辑
        }

        [Command("MAKE", MinLevel = AdminLevel.Observer, RequireGM = true,
            Description = "创建物品", Usage = "@MAKE 物品名称 [数量]")]
        public static void CmdMake(PlayerObject player, string[] args) { /* ... */ }

        // ... 其余 30+ 命令
    }
}
```

- [ ] **Step 4: 在 Player.Chat 中集成 CommandRegistry**

```csharp
// 修改 PlayerChat.cs 中的 Chat() 方法:
public void Chat(string text)
{
    // 优先尝试 GM 命令
    if (CommandRegistry.TryExecute(this, text)) return;
    
    // 原有聊天逻辑...
}
```

- [ ] **Step 5: Program.cs 启动时注册**

```csharp
CommandRegistry.ScanAssembly(Assembly.GetExecutingAssembly());
```

- [ ] **Step 6: 编译验证 + 提交**

---

### 任务 7.2：怪物数据驱动

**文件:**
- Create: `Server/Data/Behavior/MonsterBehaviorData.cs`
- Create: `Server/Data/Behavior/BehaviorLoader.cs`
- Create: `Server/Models/Monsters/DataDrivenMonster.cs`

- [ ] **Step 1: 创建行为数据模型**

```csharp
// Server/Data/Behavior/MonsterBehaviorData.cs
namespace Server.Data.Behavior
{
    public sealed class MonsterBehaviorData
    {
        public string MonsterName { get; init; } = "";
        public string AIType { get; init; } = "Aggressive";
        public int AttackRange { get; init; } = 1;
        public int ViewRange { get; init; } = 7;
        public int MoveSpeed { get; init; } = 1000;
        public int AttackSpeed { get; init; } = 2000;
        public List<int> SkillIds { get; init; } = new();
        public List<SkillCondition> SkillConditions { get; init; } = new();
        public int FleeHpPercent { get; init; } = 0;
        public int CallAllyRange { get; init; } = 0;
        public int OnDeathSkillId { get; init; } = 0;
        public List<string> SpawnOnDeath { get; init; } = new();
        public string? LuaScript { get; init; }
        public List<Point> PatrolPath { get; init; } = new();
        public bool CanTame { get; init; }
        public bool IsUndead { get; init; }
    }

    public sealed class SkillCondition
    {
        public int SkillId { get; init; }
        public string Condition { get; init; } = "Always";
        public int ConditionValue { get; init; }
    }
}
```

- [ ] **Step 2: 创建 BehaviorLoader（JSON 文件 → 内存）**

```csharp
// Server/Data/Behavior/BehaviorLoader.cs
using System.Text.Json;

namespace Server.Data.Behavior
{
    public static class BehaviorLoader
    {
        private static readonly Dictionary<string, MonsterBehaviorData> _behaviors = new();

        public static void Load(string directory)
        {
            if (!Directory.Exists(directory))
            {
                LogService.Log($"怪物行为目录不存在: {directory}");
                return;
            }

            foreach (var file in Directory.GetFiles(directory, "*.json"))
            {
                var json = File.ReadAllText(file);
                var behavior = JsonSerializer.Deserialize<MonsterBehaviorData>(json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (behavior != null)
                {
                    _behaviors[behavior.MonsterName] = behavior;
                    LogService.Log($"加载怪物行为: {behavior.MonsterName}");
                }
            }
            LogService.Log($"加载 {_behaviors.Count} 个怪物行为定义");
        }

        public static MonsterBehaviorData? Get(string name) =>
            _behaviors.TryGetValue(name, out var b) ? b : null;

        public static void Reload(string filePath)
        {
            var json = File.ReadAllText(filePath);
            var behavior = JsonSerializer.Deserialize<MonsterBehaviorData>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (behavior != null)
            {
                _behaviors[behavior.MonsterName] = behavior;
                LogService.Log($"热加载怪物行为: {behavior.MonsterName}");
            }
        }
    }
}
```

- [ ] **Step 3: 创建 DataDrivenMonster**

```csharp
// Server/Models/Monsters/DataDrivenMonster.cs
namespace Zircon.Server.Models.Monsters
{
    public sealed class DataDrivenMonster : MonsterObject
    {
        private MonsterBehaviorData? _behavior;

        public void LoadBehavior(MonsterBehaviorData behavior) => _behavior = behavior;

        public override void Process()
        {
            if (_behavior == null) { base.Process(); return; }
            // 按 JSON 定义的行为执行...
        }
    }
}
```

- [ ] **Step 4: 创建示例行为 JSON**

```json
// datas/monsters/behaviors/BanyoLordGuzak.json
{
  "monsterName": "BanyoLordGuzak",
  "aiType": "Boss",
  "attackRange": 2,
  "viewRange": 12,
  "moveSpeed": 600,
  "attackSpeed": 1500,
  "skillIds": [101, 102, 103],
  "skillConditions": [
    { "skillId": 101, "condition": "Always" },
    { "skillId": 102, "condition": "HpBelow50" }
  ],
  "fleeHpPercent": 0,
  "callAllyRange": 5,
  "spawnOnDeath": ["BanyoWarrior", "BanyoWarrior"]
}
```

- [ ] **Step: 编译验证 + 提交**

---

### 任务 7.3：Lua NPC 脚本引擎

**文件:**
- Create: `Server/Scripting/LuaNPCEngine.cs`
- Create: `datas/scripts/npc/` (示例 Lua 脚本)

- [ ] **Step 1: 添加 MoonSharp NuGet 包**

```bash
cd Server
dotnet add package MoonSharp
```

- [ ] **Step 2: 创建 LuaNPCEngine**

```csharp
// Server/Scripting/LuaNPCEngine.cs
using MoonSharp.Interpreter;

namespace Server.Scripting
{
    public static class LuaNPCEngine
    {
        private static readonly Dictionary<string, Script> _scripts = new();
        private static readonly Dictionary<string, string> _errors = new();

        public static void LoadScripts(string directory)
        {
            if (!Directory.Exists(directory)) return;

            Script.DefaultOptions.DebugPrint = s => LogService.Log($"[Lua] {s}");

            foreach (var file in Directory.GetFiles(directory, "*.lua", SearchOption.AllDirectories))
            {
                var relativePath = Path.GetRelativePath(directory, file).Replace('\\', '/');
                try
                {
                    var script = new Script();
                    // 暴露 C# API
                    script.Globals["GiveItem"] = (Action<string, int>)ScriptAPI.GiveItem;
                    script.Globals["TakeItem"] = (Action<string, int>)ScriptAPI.TakeItem;
                    script.Globals["GiveGold"] = (Action<long>)ScriptAPI.GiveGold;
                    script.Globals["TeleportTo"] = (Action<string>)ScriptAPI.TeleportTo;
                    script.Globals["Say"] = (Action<string>)ScriptAPI.Say;
                    script.Globals["GetLevel"] = (Func<int>)ScriptAPI.GetLevel;
                    script.Globals["HasItem"] = (Func<string, int, bool>)ScriptAPI.HasItem;

                    script.DoFile(file);
                    _scripts[relativePath] = script;
                    _errors.Remove(relativePath);
                }
                catch (Exception ex)
                {
                    _errors[relativePath] = ex.Message;
                    LogService.Log($"Lua脚本错误 [{relativePath}]: {ex.Message}");
                }
            }
        }

        public static DynValue Execute(PlayerObject player, NPCObject npc, string scriptName)
        {
            if (!_scripts.TryGetValue(scriptName, out var script)) return DynValue.Nil;
            ScriptAPI.SetContext(player, npc);
            return script.Call(script.Globals["main"]);
        }

        public static bool IsLoaded(string path) => _scripts.ContainsKey(path);
        public static string? GetLastError(string path) => _errors.GetValueOrDefault(path);

        public static (bool Success, string? Error, bool SyntaxValid) ReloadScript(string filePath)
        {
            // 重新加载单个脚本
            try
            {
                var script = new Script();
                script.DoFile(filePath);
                var relative = Path.GetRelativePath("./datas/scripts/", filePath).Replace('\\', '/');
                _scripts[relative] = script;
                _errors.Remove(relative);
                return (true, null, true);
            }
            catch (SyntaxErrorException ex)
            {
                return (false, ex.Message, false);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, true);
            }
        }
    }
}
```

---

### 任务 7.4：插件加载器

**文件:**
- Create: `Server/Plugins/IPlugin.cs`
- Create: `Server/Plugins/PluginLoader.cs`

```csharp
// Server/Plugins/IPlugin.cs
namespace Server.Plugins
{
    public interface IPlugin
    {
        string Name { get; }
        string Version { get; }
        string Description { get; }
        void Initialize();
        void Shutdown();
    }
}

// Server/Plugins/PluginLoader.cs
namespace Server.Plugins
{
    public sealed class PluginLoader
    {
        private readonly List<IPlugin> _loaded = new();

        public void LoadAll(string pluginDir)
        {
            if (!Directory.Exists(pluginDir)) return;
            foreach (var dll in Directory.GetFiles(pluginDir, "*.dll"))
            {
                try
                {
                    var asm = Assembly.LoadFrom(dll);
                    foreach (var type in asm.GetTypes())
                    {
                        if (typeof(IPlugin).IsAssignableFrom(type) && !type.IsAbstract)
                        {
                            var plugin = (IPlugin)Activator.CreateInstance(type)!;
                            plugin.Initialize();
                            _loaded.Add(plugin);
                            LogService.Log($"插件已加载: {plugin.Name} v{plugin.Version}");
                        }
                    }
                    CommandRegistry.ScanAssembly(asm);
                }
                catch (Exception ex) { LogService.Log($"加载插件失败: {dll} - {ex.Message}"); }
            }
        }

        public void Shutdown() { foreach (var p in _loaded) p.Shutdown(); }
    }
}
```

---

### 任务 7.5：热重载服务

**文件:**
- Create: `Server/Envir/HotReloadService.cs`

```csharp
// Server/Envir/HotReloadService.cs
namespace Server.Envir
{
    public static class HotReloadService
    {
        private static FileSystemWatcher? _scriptWatcher;
        private static FileSystemWatcher? _behaviorWatcher;

        public static void Start()
        {
            _scriptWatcher = new FileSystemWatcher("./datas/scripts/", "*.lua")
            {
                EnableRaisingEvents = true,
                IncludeSubdirectories = true
            };
            _scriptWatcher.Changed += (_, e) =>
            {
                LogService.Log($"脚本变更: {e.Name}");
                LuaNPCEngine.ReloadScript(e.FullPath);
            };

            _behaviorWatcher = new FileSystemWatcher("./datas/monsters/behaviors/", "*.json")
            {
                EnableRaisingEvents = true
            };
            _behaviorWatcher.Changed += (_, e) =>
            {
                LogService.Log($"怪物行为变更: {e.Name}");
                BehaviorLoader.Reload(e.FullPath);
            };
        }

        public static void Stop()
        {
            _scriptWatcher?.Dispose();
            _behaviorWatcher?.Dispose();
        }
    }
}
```

---

## 子计划 C2：假人系统（阶段 8）

### 任务 8.1：BotProfile 与配置

**文件:**
- Create: `Server/Models/Bots/BotProfile.cs`
- Create: `datas/bots/profiles/` (示例 JSON)

（代码内容参考设计文档阶段 8.2）

---

### 任务 8.2：BotPlayer 实现

**文件:**
- Create: `Server/Models/Bots/BotPlayer.cs`

```csharp
// Server/Models/Bots/BotPlayer.cs
namespace Zircon.Server.Models.Bots
{
    public sealed class BotPlayer : MonsterObject
    {
        public override ObjectType Race => ObjectType.Player;
        public MirClass Class { get; private set; }
        public BotProfile Profile { get; private set; } = null!;
        public BotBehaviorType CurrentBehavior { get; set; }
        public DateTime NextBehaviorSwitch;

        public static BotPlayer Create(BotProfile profile, Map spawnMap)
        {
            // 从 profile 随机生成假人（等级/职业/装备/出生点）
        }

        public override void Process()
        {
            base.Process();
            if (DateTime.UtcNow >= NextBehaviorSwitch)
                SwitchBehavior();
            ExecuteBehavior();
        }
    }
}
```

---

### 任务 8.3 - 8.5：行为模块 + ChatService + BotManager

**文件:**
- Create: `Server/Models/Bots/Behaviors/BehaviorGrind.cs`
- Create: `Server/Models/Bots/Behaviors/BehaviorIdle.cs`
- Create: `Server/Models/Bots/Behaviors/BehaviorPK.cs`
- Create: `Server/Models/Bots/Behaviors/BehaviorFarm.cs`
- Create: `Server/Models/Bots/Behaviors/BehaviorTrade.cs`
- Create: `Server/Models/Bots/Behaviors/BehaviorExplore.cs`
- Create: `Server/Models/Bots/Chat/ChatService.cs`
- Create: `Server/Models/Bots/BotManager.cs`

（代码内容参考设计文档阶段 8.4-8.6）

---

### 任务 8.6：GM 命令

**文件:**
- Create: `Server/Commands/BotCommands.cs`

```csharp
[Command("BOT", MinLevel = AdminLevel.Operator, RequireGM = true)]
[Command("BOT_COUNT", MinLevel = AdminLevel.Operator, RequireGM = true)]
[Command("BOT_AUTO", MinLevel = AdminLevel.Operator, RequireGM = true)]
[Command("BOT_CLEAR", MinLevel = AdminLevel.Operator, RequireGM = true)]
[Command("BOT_CHAT", MinLevel = AdminLevel.Operator, RequireGM = true)]
```

---

## 子计划 C3：阵营系统（阶段 11）

**概要:** 参考设计文档阶段 11，创建：
- `Server/Models/Factions/FactionData.cs` — 阵营定义/声望等级
- `Server/Models/Factions/FactionManager.cs` — 管理/加入/退出/击杀奖励
- `Server/Models/Factions/FactionWar.cs` — 阵营战实例/据点占领
- `Server/Commands/FactionCommands.cs` — GM命令
- `datas/factions/*.json` — 阵营配置

**工作量:** 3天

---

## 子计划 C4：多城堡攻城（阶段 12）

**概要:** 参考设计文档阶段 12，创建：
- `Server/Models/Castles/CastleData.cs` — 城堡定义/城门/城墙/时间表
- `Server/Models/Castles/CastleSiegeManager.cs` — 多城堡管理
- `Server/Models/Castles/CastleSiege.cs` — 攻城状态机
- `Server/Commands/CastleCommands.cs` — GM命令
- `datas/castles/*.json` — 城堡配置

**工作量:** 3天

---

## 子计划 C5：英雄系统（阶段 13）

**概要:** 参考设计文档阶段 13，创建：
- `Server/Models/Heroes/HeroDefinition.cs` — 英雄模板
- `Server/Models/Heroes/HeroInstance.cs` — 英雄实例
- `Server/Models/Heroes/HeroManager.cs` — 管理/招募/出战
- `Server/Models/Heroes/Behavior/HeroBehavior.cs` — Follow/Attack/Defend/Auto
- `Server/Commands/HeroCommands.cs` — GM命令
- `datas/heroes/*.json` — 英雄配置

**工作量:** 4天

---

## Plan C 完成标准

- [x] 新增 GM 命令仅需 `[Command]` 标注一个方法
- [x] 新增怪物行为仅需添加 JSON 文件
- [x] NPC 脚本支持 Lua 编写
- [x] 插件 DLL 放入 plugins/ 自动加载
- [x] 修改 Lua/JSON 自动热加载
- [x] 假人可按配置自动创建/活动/聊天
- [x] 阵营加入/退出/PK声望/阵营战可玩
- [x] 多城堡攻城自动按时间表触发
- [x] 英雄招募/出战/装备/升级可玩

**总工作量:** 17天（7: 4天 + 8: 3天 + 11: 3天 + 12: 3天 + 13: 4天）

---

**Plan C 结束。通过后进入 Plan D（阶段 9-10, 14-15）：多端 + 多服 + Web管理 + 双数据库。**
