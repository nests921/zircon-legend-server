using System.Text.Json;
using Server.Envir;

namespace Server.Data.Behavior
{
    /// <summary>
    /// 从 JSON 文件加载怪物行为配置，按怪物名称缓存。
    /// </summary>
    public static class BehaviorLoader
    {
        private static readonly Dictionary<string, MonsterBehaviorData> _behaviors = new(StringComparer.OrdinalIgnoreCase);
        private static readonly string _dataDir = "./datas/monsters/behaviors";
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
        };

        /// <summary>
        /// 加载所有行为 JSON，已加载的会被覆盖更新。
        /// </summary>
        public static void LoadAll()
        {
            if (!Directory.Exists(_dataDir))
            {
                LogService.Log($"[行为数据] 目录不存在: {_dataDir}");
                return;
            }

            int count = 0;
            foreach (var file in Directory.GetFiles(_dataDir, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var data = JsonSerializer.Deserialize<MonsterBehaviorData>(json, _jsonOptions);
                    if (data == null || string.IsNullOrWhiteSpace(data.MonsterName))
                    {
                        LogService.Log($"[行为数据] 跳过无效文件: {file}");
                        continue;
                    }

                    _behaviors[data.MonsterName] = data;
                    count++;
                }
                catch (Exception ex)
                {
                    LogService.Log($"[行为数据] 加载失败: {file} - {ex.Message}");
                }
            }

            LogService.Log($"[行为数据] 共加载 {count} 条怪物行为配置");
        }

        /// <summary>
        /// 加载单个 JSON 文件（热重载用）。
        /// </summary>
        public static void LoadFile(string filePath)
        {
            try
            {
                var json = File.ReadAllText(filePath);
                var data = JsonSerializer.Deserialize<MonsterBehaviorData>(json, _jsonOptions);
                if (data == null || string.IsNullOrWhiteSpace(data.MonsterName))
                {
                    LogService.Log($"[行为数据-热重载] 跳过无效文件: {filePath}");
                    return;
                }

                _behaviors[data.MonsterName] = data;
                LogService.Log($"[行为数据-热重载] 已更新: {data.MonsterName}");
            }
            catch (Exception ex)
            {
                LogService.Log($"[行为数据-热重载] 失败: {filePath} - {ex.Message}");
            }
        }

        /// <summary>
        /// 获取指定怪物的行为配置，未找到返回 null。
        /// </summary>
        public static MonsterBehaviorData? GetBehavior(string monsterName)
        {
            return _behaviors.GetValueOrDefault(monsterName);
        }

        /// <summary>
        /// 获取所有已加载的行为配置。
        /// </summary>
        public static IEnumerable<MonsterBehaviorData> GetAllBehaviors() => _behaviors.Values;
    }
}
