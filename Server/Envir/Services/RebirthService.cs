using System.Drawing;

namespace Server.Envir
{
    /// <summary>
    /// 转生服务 — 管理转生标识的加载/热重载
    /// </summary>
    public static class RebirthService
    {
        public static TagRebirthInfo[] RebirthInfoList { get; private set; } =
        [
            new TagRebirthInfo("", Color.White),
            new TagRebirthInfo("①", Color.DeepPink),
            new TagRebirthInfo("②", Color.DeepPink),
            new TagRebirthInfo("③", Color.DeepPink),
            new TagRebirthInfo("④", Color.DeepPink),
            new TagRebirthInfo("⑤", Color.DeepPink),
            new TagRebirthInfo("⑥", Color.DeepPink),
            new TagRebirthInfo("⑦", Color.DeepPink),
        ];

        /// <summary>
        /// 加载转生标识配置
        /// </summary>
        public static string LoadRebirthInfo()
        {
            if (string.IsNullOrEmpty(Config.转生标识设置文件) || !File.Exists(Config.转生标识设置文件))
            {
                LogService.Log($"转生标识配置文件不存在: {Config.转生标识设置文件}，使用默认值");
                return "";
            }

            try
            {
                var lines = File.ReadAllLines(Config.转生标识设置文件)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l))
                    .ToList();

                var result = new List<TagRebirthInfo>();
                result.Add(new TagRebirthInfo("", Color.White)); // 0转

                foreach (var line in lines)
                {
                    string[] parts = line.Split(' ');
                    if (parts.Length < 2) continue;

                    string mark = parts[0];
                    if (!Color.TryParse(parts[1], out Color color))
                        continue;

                    result.Add(new TagRebirthInfo(mark, color));
                }

                if (result.Count <= Config.最大转生次数)
                {
                    LogService.Log($"转生标识文件中的设置少于允许的最大转生次数，使用默认转生标识设置");
                    return "";
                }

                RebirthInfoList = result.ToArray();
                LogService.Log($"已加载 {RebirthInfoList.Length} 个转生标识");

                return "";
            }
            catch (Exception ex)
            {
                LogService.Log($"加载转生标识异常: {ex.Message}");
                return ex.Message;
            }
        }

        /// <summary>
        /// 获取转生标识
        /// </summary>
        public static TagRebirthInfo GetRebirthInfo(int rebirthLevel)
        {
            if (rebirthLevel < 0 || rebirthLevel >= RebirthInfoList.Length)
                return RebirthInfoList[0];

            return RebirthInfoList[rebirthLevel];
        }
    }

    /// <summary>
    /// 转生标识信息
    /// </summary>
    public struct TagRebirthInfo(string mark, Color color)
    {
        public string Mark = mark;
        public Color NameColor = color;
    }
}
