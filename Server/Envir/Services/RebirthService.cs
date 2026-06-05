using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Library;

namespace Server.Envir
{
    /// <summary>
    /// 转生服务 — 管理转生标识配置的加载与转生信息结构
    /// </summary>
    public static class RebirthService
    {
        /// <summary>
        /// 转生标识列表（数组索引 = 转生等级）
        /// </summary>
        public static TagRebirthInfo[] RebirthInfoList =
        [
            new ("", Color.White),
            new ("①", Color.DeepPink),
            new ("②", Color.DeepPink),
            new ("③", Color.DeepPink),
            new ("④", Color.DeepPink),
            new ("⑤", Color.DeepPink),
            new ("⑥", Color.DeepPink),
            new ("⑦", Color.DeepPink),
        ];

        /// <summary>
        /// 从配置文件加载转生标识设置
        /// </summary>
        public static string LoadRebirthInfo()
        {
            if (string.IsNullOrEmpty(Config.转生标识设置文件))
                return $"配置项 [转生标识设置文件] 为空，使用默认转生标识";

            if (!File.Exists(Config.转生标识设置文件))
                return $"配置项 [转生标识设置文件] 指向的文件不存在，使用默认转生标识设置";

            int limit = Config.最高转生次数 + 1;
            List<TagRebirthInfo> result = new();

            var lines = File.ReadAllLines(Config.转生标识设置文件);
            foreach (var line in lines)
            {
                var parts1 = line.Trim().Split(' ');
                var mark = "";

                if (parts1 == null || parts1.Length <= 0)
                    continue;

                string colorStr = parts1[0];

                if (parts1.Length >= 2)
                {
                    mark = parts1[0];
                    colorStr = parts1[1];
                }

                var parts2 = colorStr.Split(',');
                if (parts2.Length != 3
                    || !int.TryParse(parts2[0], out var r)
                    || !int.TryParse(parts2[1], out var g)
                    || !int.TryParse(parts2[2], out var b))
                    return $"{Config.转生标识设置文件} 中的格式错误，使用默认转生标识设置";

                try { result.Add(new TagRebirthInfo(mark, Color.FromArgb(255, r, g, b))); }
                catch
                { return $"{Config.转生标识设置文件} 中的格式错误，使用默认转生标识设置"; }
            }

            if (result.Count < limit)
                return $"{Config.转生标识设置文件} 中的转生设置少于允许的最大转生次数，使用默认转生标识设置";

            RebirthInfoList = result.ToArray();
            return "";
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
