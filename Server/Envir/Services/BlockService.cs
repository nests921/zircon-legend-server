namespace Server.Envir
{
    /// <summary>
    /// 封禁服务 — 管理设备封禁列表的加载/保存/查询
    /// </summary>
    public static class BlockService
    {
        private static readonly Dictionary<string, TagBlockInfo> dictDeviceBlock = new();

        private struct TagBlockInfo
        {
            public DateTime BlockTime;
            public string Season;
        }

        /// <summary>
        /// 加载设备封禁列表
        /// </summary>
        public static void LoadBlock()
        {
            dictDeviceBlock.Clear();
            try
            {
                if (!File.Exists(@"./datas/block_devices.txt"))
                {
                    LogService.Log("设备封禁列表文件不存在，跳过加载。");
                    return;
                }

                using var stream = new StreamReader(@"./datas/block_devices.txt");
                string? line;
                while ((line = stream.ReadLine()) != null)
                {
                    string[] parts = line.Trim().Split(' ');
                    if (parts.Length < 2) continue;

                    if (!DateTime.TryParse(parts[1], out DateTime blockTime))
                        continue;

                    dictDeviceBlock[parts[0]] = new TagBlockInfo
                    {
                        BlockTime = blockTime,
                        Season = parts.Length >= 3 ? parts[2] : ""
                    };
                }

                LogService.Log($"已加载 {dictDeviceBlock.Count} 条设备封禁记录");
            }
            catch (Exception ex)
            {
                LogService.Log($"加载设备封禁列表异常: {ex.Message}");
            }
        }

        /// <summary>
        /// 检查设备是否被封禁
        /// </summary>
        public static bool IsDeviceBlocked(string deviceId, out DateTime blockUntil)
        {
            if (dictDeviceBlock.TryGetValue(deviceId, out var info))
            {
                blockUntil = info.BlockTime;
                return info.BlockTime > DateTime.Now;
            }

            blockUntil = DateTime.MinValue;
            return false;
        }

        /// <summary>
        /// 保存设备封禁列表
        /// </summary>
        public static void SaveBlock()
        {
            try
            {
                using var writer = new StreamWriter(@"./datas/block_devices.txt", false);
                foreach (var kv in dictDeviceBlock)
                {
                    writer.WriteLine($"{kv.Key} {kv.Value.BlockTime:yyyy-MM-dd HH:mm:ss} {kv.Value.Season}");
                }
            }
            catch (Exception ex)
            {
                LogService.Log($"保存设备封禁列表异常: {ex.Message}");
            }
        }
    }
}
