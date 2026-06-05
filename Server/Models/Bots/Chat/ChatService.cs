using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server.Envir;

namespace Zircon.Server.Models.Bots.Chat
{
    /// <summary>
    /// 假人聊天服务 — 从模板文件加载聊天内容并根据上下文随机发送
    /// </summary>
    public static class ChatService
    {
        /// <summary>聊天模板缓存 { 分类名称 -> 消息列表 }</summary>
        private static readonly Dictionary<string, List<string>> _templates = new();

        /// <summary>是否已加载模板</summary>
        private static bool _loaded = false;

        /// <summary>模板文件目录</summary>
        private const string TemplateDir = "./datas/bots/chat/";

        /// <summary>加载所有聊天模板文件</summary>
        public static void LoadTemplates()
        {
            _templates.Clear();

            if (!Directory.Exists(TemplateDir))
            {
                LogService.Log($"[假人聊天] 模板目录不存在: {TemplateDir}");
                _loaded = true;
                return;
            }

            var files = Directory.GetFiles(TemplateDir, "*.txt");
            if (files.Length == 0)
            {
                LogService.Log($"[假人聊天] 模板目录中没有 .txt 文件");
                _loaded = true;
                return;
            }

            foreach (var file in files)
            {
                string category = Path.GetFileNameWithoutExtension(file);
                var lines = new List<string>();

                try
                {
                    foreach (var line in File.ReadAllLines(file))
                    {
                        string trimmed = line.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;
                        lines.Add(trimmed);
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"[假人聊天] 加载模板文件失败: {file} - {ex.Message}");
                    continue;
                }

                if (lines.Count > 0)
                {
                    _templates[category] = lines;
                }
            }

            _loaded = true;
            LogService.Log($"[假人聊天] 已加载 {_templates.Count} 个分类, 共 {_templates.Values.Sum(l => l.Count)} 条消息");
        }

        /// <summary>
        /// 获取指定分类的随机聊天消息
        /// </summary>
        /// <param name="category">分类名称（如 "通用", "战斗中", "安全区", "低血量"）</param>
        /// <param name="bot">发送消息的假人（用于根据上下文生成个性化消息）</param>
        /// <returns>消息文本，无可用的模板时返回 null</returns>
        public static string GetRandomMessage(string category, BotPlayer bot)
        {
            if (!_loaded)
            {
                LoadTemplates();
            }

            // 优先从指定分类获取
            if (_templates.TryGetValue(category, out var messages) && messages.Count > 0)
            {
                return messages[SEnvir.Random.Next(messages.Count)];
            }

            // 回退到通用分类
            if (category != "通用" && _templates.TryGetValue("通用", out var general) && general.Count > 0)
            {
                return general[SEnvir.Random.Next(general.Count)];
            }

            return null;
        }

        /// <summary>重新加载模板</summary>
        public static void Reload()
        {
            _loaded = false;
            _templates.Clear();
            LoadTemplates();
        }
    }
}
