using System.Reflection;
using Server.Envir;
using Zircon.Server.Models;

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
                        Name = attr.Name, MinLevel = attr.MinLevel, RequireGM = attr.RequireGM,
                        Description = attr.Description, Usage = attr.Usage, Handler = method, Source = type
                    };
                    LogService.Log($"注册GM命令: @{attr.Name}");
                }
            }
        }

        public static bool TryExecute(PlayerObject player, string rawText)
        {
            if (!rawText.StartsWith('@')) return false;
            var parts = rawText[1..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            if (!_commands.TryGetValue(parts[0], out var entry)) return false;
            if (_disabled.Contains(parts[0])) return false;
            try
            {
                string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();
                entry.Handler.Invoke(null, new object[] { player, args });
            }
            catch (Exception ex) { LogService.Log(ex); }
            return true;
        }

        public static void Disable(string name) => _disabled.Add(name);
        public static void Enable(string name) => _disabled.Remove(name);
        public static bool IsDisabled(string name) => _disabled.Contains(name);
        public static IEnumerable<CommandEntry> GetAllCommands() => _commands.Values;
        public static CommandEntry? GetCommand(string name) => _commands.GetValueOrDefault(name);

        public sealed class CommandEntry
        {
            public string Name = ""; public AdminLevel MinLevel; public bool RequireGM;
            public string Description = ""; public string Usage = "";
            public MethodInfo Handler = null!; public Type Source = null!;
        }
    }
}
