using System.Collections.Generic;
using System.IO;
using Library;

namespace Server.Envir
{
    /// <summary>
    /// 客户端升级服务 — 管理客户端文件哈希列表，支持客户端自动更新检测
    /// </summary>
    public static class ClientUpgradeService
    {
        /// <summary>
        /// 客户端文件哈希字典（路径 -> 升级条目）
        /// </summary>
        public static Dictionary<string, ClientUpgradeItem> ClientFileHash { get; } = new Dictionary<string, ClientUpgradeItem>();

        /// <summary>
        /// 是否支持客户端升级
        /// </summary>
        public static bool SupportClientUpgrade { get => ClientFileHash.Count > 0; }

        /// <summary>
        /// 加载客户端文件哈希列表
        /// </summary>
        public static void LoadClientHash()
        {
            ClientFileHash.Clear();
            Config.ClientPath = Config.ClientPath.Trim();

            if (string.IsNullOrEmpty(Config.ClientPath) || !Directory.Exists(Config.ClientPath))
            {
                LogService.Log($"客户端更新路径无效，请确保该路径存在并有读取权限：{Config.ClientPath}");
                return;
            }

            LogService.Log($"生成客户端更新列表 ...");
            DirectoryInfo di = new DirectoryInfo(Config.ClientPath);
            LoadDirHash(di, @"./");
            LogService.Log($"客户端更新列表已成功生成，共 {ClientFileHash.Count} 个文件");
        }

        /// <summary>
        /// 保存哈希文件（原始代码保留但未被调用）
        /// </summary>
        public static void SaveHashFile(string filename)
        {
            using (StreamWriter sw = new StreamWriter(filename, false))
            {
                foreach (var item in ClientFileHash)
                {
                    sw.WriteLine($"{item.Key}={item.Value.Size},{item.Value.Hash}");
                }
            }
        }

        /// <summary>
        /// 递归加载目录下的所有文件哈希
        /// </summary>
        private static void LoadDirHash(DirectoryInfo di, string keyroot)
        {
            FileInfo[] files = di.GetFiles();
            byte[] datas;
            string key;
            foreach (var file in files)
            {
                key = Path.Combine(keyroot, file.Name);
                datas = File.ReadAllBytes(file.FullName);
                ClientFileHash[key] = new ClientUpgradeItem()
                {
                    Key = key,
                    Size = datas.Length,
                    Hash = Functions.CalcMD5(datas),
                };
            }

            DirectoryInfo[] directories = di.GetDirectories();
            foreach (var dir in directories)
            {
                LoadDirHash(dir, Path.Combine(keyroot, $"{dir.Name}/"));
            }
        }
    }
}
