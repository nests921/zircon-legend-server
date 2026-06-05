namespace Server.Envir
{
    /// <summary>
    /// 客户端升级服务 — 管理客户端文件的 hash 清单，供微端/启动器对比更新
    /// </summary>
    public static class ClientUpgradeService
    {
        public static Dictionary<string, ClientUpgradeItem> ClientFileHash { get; } = new Dictionary<string, ClientUpgradeItem>();

        public static bool SupportClientUpgrade => ClientFileHash.Count > 0;

        /// <summary>
        /// 加载客户端更新文件清单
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

            LogService.Log("生成客户端更新列表 ...");
            DirectoryInfo di = new DirectoryInfo(Config.ClientPath);
            LoadDirHash(di, @"./");
            LogService.Log($"客户端更新列表已成功生成，共 {ClientFileHash.Count} 个文件");
        }

        private static void LoadDirHash(DirectoryInfo di, string root)
        {
            foreach (FileInfo file in di.GetFiles())
            {
                string relativePath = Path.GetRelativePath(root, file.FullName).Replace('\\', '/');
                string md5 = ComputeFileMD5(file.FullName);
                ClientFileHash[relativePath] = new ClientUpgradeItem
                {
                    RelativePath = relativePath,
                    MD5 = md5,
                    Size = file.Length
                };
            }

            foreach (DirectoryInfo subDir in di.GetDirectories())
            {
                LoadDirHash(subDir, root);
            }
        }

        private static string ComputeFileMD5(string filePath)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = md5.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLower();
        }
    }

    /// <summary>
    /// 客户端升级文件项
    /// </summary>
    public sealed class ClientUpgradeItem
    {
        public string RelativePath { get; init; } = "";
        public string MD5 { get; init; } = "";
        public long Size { get; init; }
    }
}
