using System;
using System.Collections.Generic;
using System.IO;
using Library;

namespace Server.Envir
{
    /// <summary>
    /// 设备封禁服务 — 管理硬件标识黑名单的加载、检查、添加与移除
    /// </summary>
    public static class BlockService
    {
        private struct TagBlockInfo()
        {
            public DateTime BlockTime = DateTime.MinValue;
            public string Season = "";
        }

        private static readonly Dictionary<string, TagBlockInfo> dictDeviceBlock = new Dictionary<string, TagBlockInfo>();

        /// <summary>
        /// 从文件加载设备黑名单
        /// </summary>
        public static void LoadBlock()
        {
            dictDeviceBlock.Clear();

            if (!File.Exists(@"./datas/block_devices.txt"))
            {
                LogService.Log("设备封禁列表文件不存在，跳过加载。");
                return;
            }

            try
            {
                using var stream = new StreamReader(@"./datas/block_devices.txt");
                string? line;
                while ((line = stream.ReadLine()) != null)
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 3)
                        continue;

                    if (!DateTime.TryParse(parts[1], out var time))
                        continue;

                    dictDeviceBlock.Add(parts[0], new TagBlockInfo
                    {
                        BlockTime = time,
                        Season = parts[2]
                    });
                }

                LogService.Log($"共加载设备黑名单 {dictDeviceBlock.Count} 条");
            }
            catch (Exception ex) { LogService.Log(ex); }
        }

        /// <summary>
        /// 检查指定设备标识是否被封禁
        /// </summary>
        public static bool TryGetBlockTime(string checkSum, out DateTime blockTime)
        {
            if (dictDeviceBlock.TryGetValue(checkSum, out var block) && block.BlockTime > SEnvir.Now.ToLocalTime())
            {
                blockTime = block.BlockTime;
                return true;
            }

            blockTime = DateTime.MinValue;
            return false;
        }

        /// <summary>
        /// 添加设备到黑名单
        /// </summary>
        public static void Add(string num, DateTime expired, string season = "")
        {
            expired = expired.ToLocalTime();
            if (dictDeviceBlock.ContainsKey(num))
                dictDeviceBlock[num] = new TagBlockInfo
                {
                    BlockTime = expired,
                    Season = season
                };
            else
                dictDeviceBlock.Add(num, new TagBlockInfo
                {
                    BlockTime = expired,
                    Season = season
                });

            using var stream = new StreamWriter(@"./datas/block_devices.txt", false);
            foreach (var pair in dictDeviceBlock)
                stream.WriteLine($"{pair.Key}|{pair.Value.BlockTime}|{pair.Value.Season}");

            LogService.Log($"设备被列入登录黑名单：{num} {season}");
        }

        /// <summary>
        /// 从黑名单移除设备
        /// </summary>
        public static void Remove(string num)
        {
            if (dictDeviceBlock.ContainsKey(num))
                dictDeviceBlock.Remove(num);

            using var stream = new StreamWriter(@"./datas/block_devices.txt", false);
            foreach (var pair in dictDeviceBlock)
                stream.WriteLine($"{pair.Key}|{pair.Value.BlockTime}|{pair.Value.Season}");

            LogService.Log($"设备从登录黑名单中移除：{num}");
        }
    }
}
