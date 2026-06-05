using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using Library;
using Library.ContentSafe.SensitiveWord;
using Serilog;

namespace Server.Envir
{
    /// <summary>
    /// 日志服务 — 管理游戏日志和聊天日志的收集与输出
    /// </summary>
    public static class LogService
    {
        public static ConcurrentQueue<string> DisplayLogs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> Logs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> DisplayChatLogs { get; set; } = new ConcurrentQueue<string>();
        public static ConcurrentQueue<string> ChatLogs { get; set; } = new ConcurrentQueue<string>();
        public static WordsLibrary? SensitiveWords = null;

        /// <summary>
        /// 记录普通日志
        /// </summary>
        public static void Log(string log, bool hardLog = true)
        {
            // 控制台输出依然使用原有的 DisplayLogs 队列
            DateTime now = Time.Now.ToLocalTime();
            string formatted = $"[{now:yyyy-MM-dd HH:mm:ss}]: {log}";

            if (DisplayLogs.Count < ServerConstants.MaxDisplayLogs)
                DisplayLogs.Enqueue(formatted);

            if (hardLog)
            {
                Serilog.Log.Information("{Message}", log);  // 结构化日志
                if (Logs.Count < ServerConstants.MaxFileLogs)
                    Logs.Enqueue(formatted);
            }
        }

        /// <summary>
        /// 记录异常日志（含堆栈跟踪）
        /// </summary>
        public static void Log(Exception ex)
        {
            Log(ex.Message);

            if (!string.IsNullOrEmpty(ex.StackTrace))
                Log(ex.StackTrace);

            if (ex.InnerException != null)
                Log(ex.InnerException);
        }

        /// <summary>
        /// 记录聊天日志
        /// </summary>
        public static void LogChat(string log)
        {
            log = string.Format("[{0:F}]: {1}", Time.Now.ToLocalTime(), log);

            if (DisplayChatLogs.Count < 500)
                DisplayChatLogs.Enqueue(log);

            if (ChatLogs.Count < ServerConstants.MaxFileLogs)
                ChatLogs.Enqueue(log);
        }

        /// <summary>
        /// 将内存中的日志批量写入磁盘文件
        /// </summary>
        public static void WriteLogs()
        {
            List<string> lines = new List<string>();
            while (!Logs.IsEmpty)
            {
                string line;
                if (!Logs.TryDequeue(out line)) continue;
                lines.Add(line);
            }

            File.AppendAllLines("./datas/Logs.txt", lines);

            lines.Clear();

            while (!ChatLogs.IsEmpty)
            {
                string line;
                if (!ChatLogs.TryDequeue(out line)) continue;
                lines.Add(line);
            }

            File.AppendAllLines("./datas/Chat Logs.txt", lines);

            lines.Clear();
        }
    }
}
