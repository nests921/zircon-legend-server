using System.Collections.Concurrent;
using System.Drawing;
using Library;
using MoonSharp.Interpreter;
using Server.DBModels;
using Server.Envir;
using Zircon.Server.Models;

namespace Server.Scripting
{
    /// <summary>
    /// Lua NPC 脚本引擎 — 使用 MoonSharp 加载执行 .lua 脚本，
    /// 向 Lua 环境暴露 GiveItem/TakeItem/GiveGold/TeleportTo/Say 等 C# API。
    /// </summary>
    public static class LuaNPCEngine
    {
        private static readonly ConcurrentDictionary<string, Script> _scripts = new(StringComparer.OrdinalIgnoreCase);
        private static readonly string _scriptsDir = "./datas/scripts";
        private static bool _initialized;

        /// <summary>
        /// 初始化引擎，注册 API 并加载所有脚本。
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            // 注册 Lua 加载路径
            Script.DefaultOptions.ScriptLoader = new MoonSharp.Interpreter.Loaders.FileSystemScriptLoader
            {
                ModulePaths = new[] { $"{_scriptsDir}/?.lua", $"{_scriptsDir}/npc/?.lua" }
            };

            // 注册自定义类型
            UserData.RegisterType<LuaNPCContext>();

            LogService.Log("[Lua引擎] 初始化完成");
        }

        /// <summary>
        /// 加载指定路径的 Lua 脚本并缓存。
        /// </summary>
        public static Script? LoadScript(string relativePath)
        {
            if (_scripts.TryGetValue(relativePath, out var existing))
                return existing;

            var fullPath = Path.Combine(_scriptsDir, relativePath);
            if (!File.Exists(fullPath))
            {
                LogService.Log($"[Lua引擎] 脚本不存在: {fullPath}");
                return null;
            }

            try
            {
                var script = new Script(CoreModules.Preset_Complete);
                // 注册全局 API 表
                script.Globals["API"] = new LuaNPCContext();

                var code = File.ReadAllText(fullPath);
                script.DoString(code, null, fullPath);

                _scripts[relativePath] = script;
                LogService.Log($"[Lua引擎] 加载脚本: {relativePath}");
                return script;
            }
            catch (Exception ex)
            {
                LogService.Log($"[Lua引擎] 加载脚本失败 [{relativePath}]: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 重新加载单个脚本（热重载用）。
        /// </summary>
        public static void ReloadScript(string fullPath)
        {
            var relative = Path.GetRelativePath(_scriptsDir, fullPath).Replace('\\', '/');
            _scripts.TryRemove(relative, out _);
            LoadScript(relative);
        }

        /// <summary>
        /// 调用脚本中的指定函数。
        /// </summary>
        public static DynValue? CallFunction(string scriptPath, string functionName, PlayerObject player, NPCObject npc)
        {
            var script = LoadScript(scriptPath);
            if (script == null) return null;

            try
            {
                var ctx = new LuaNPCContext { Player = player, NPC = npc };
                script.Globals["API"] = ctx;

                var func = script.Globals.Get(functionName);
                if (func == null || func.Type != DataType.Function) return null;

                return script.Call(func);
            }
            catch (Exception ex)
            {
                LogService.Log($"[Lua引擎] 调用函数失败 [{scriptPath}.{functionName}]: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 获取所有已加载脚本的路径。
        /// </summary>
        public static IEnumerable<string> GetLoadedScripts() => _scripts.Keys;

        /// <summary>
        /// 清空脚本缓存（完全重载时使用）。
        /// </summary>
        public static void ClearCache() => _scripts.Clear();
    }

    /// <summary>
    /// 暴露给 Lua 的 NPC 操作上下文。
    /// </summary>
    [MoonSharpUserData]
    public class LuaNPCContext
    {
        public PlayerObject Player { get; init; } = null!;
        public NPCObject NPC { get; init; } = null!;

        /// <summary>给玩家物品 (物品名称, 数量)</summary>
        public bool GiveItem(string itemName, int count = 1)
        {
            var info = SEnvir.GetItemInfo(itemName);
            if (info == null) return false;

            var item = SEnvir.CreateDropItem(info, 0);
            item.Count = Math.Min(count, info.StackSize);
            Player.GainItem(item);
            return true;
        }

        /// <summary>从玩家身上拿走物品 (物品名称, 数量)</summary>
        public bool TakeItem(string itemName, int count = 1)
        {
            int removed = 0;
            for (int i = Player.Character.Items.Count - 1; i >= 0; i--)
            {
                var item = Player.Character.Items[i];
                if (item == null) continue;
                if (item.Info == null || !string.Equals(item.Info.ItemName, itemName, StringComparison.OrdinalIgnoreCase))
                    continue;

                int toRemove = (int)Math.Min(item.Count > 0 ? item.Count : 1, count - removed);
                if (item.Count > 0)
                {
                    item.Count -= toRemove;
                    if (item.Count <= 0)
                        Player.RemoveItem(item);
                }
                else
                {
                    Player.RemoveItem(item);
                }
                removed += toRemove;
                if (removed >= count) break;
            }
            return removed > 0;
        }

        /// <summary>给玩家金币</summary>
        public void GiveGold(int amount)
        {
            Player.Gold += amount;
            Player.GoldChanged();
        }

        /// <summary>传送玩家到指定地图 (地图文件名, X, Y)</summary>
        public bool TeleportTo(string mapFileName, int x, int y)
        {
            var mapInfo = SEnvir.MapInfoList.Binding
                .FirstOrDefault(m => string.Equals(m.FileName, mapFileName, StringComparison.OrdinalIgnoreCase));
            if (mapInfo == null) return false;
            var map = SEnvir.GetMap(mapInfo);
            if (map == null) return false;
            var point = new Point(x, y);
            if (map.GetCell(point) == null) return false;
            Player.Teleport(map, point);
            return true;
        }

        /// <summary>NPC 对玩家说话</summary>
        public void Say(string message)
        {
            Player.Connection.ReceiveChat(message, MessageType.System);
        }
    }
}
