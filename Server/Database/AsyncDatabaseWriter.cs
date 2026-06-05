using System.Threading.Channels;
using MirDB;
using Server.Envir;

namespace Server.Database
{
    /// <summary>
    /// 异步数据库写入器 — 在独立线程中批量处理数据库写入操作
    /// </summary>
    public sealed class AsyncDatabaseWriter : IDisposable
    {
        private readonly Channel<Action<Session>> _writeQueue;
        private readonly Session _session;
        private readonly CancellationTokenSource _cts = new();
        private readonly Thread _workerThread;

        /// <summary>
        /// 创建异步写入器并启动后台线程
        /// </summary>
        public AsyncDatabaseWriter(Session session)
        {
            _session = session;
            _writeQueue = Channel.CreateBounded<Action<Session>>(
                new BoundedChannelOptions(50000)
                {
                    FullMode = BoundedChannelFullMode.Wait,
                    SingleWriter = false,
                    SingleReader = true
                });

            _workerThread = new Thread(ProcessQueue) { IsBackground = true, Name = "DBWriter" };
            _workerThread.Start();
        }

        /// <summary>
        /// 将写入操作加入队列
        /// </summary>
        public ValueTask EnqueueWrite(Action<Session> writeAction)
        {
            return _writeQueue.Writer.WriteAsync(writeAction, _cts.Token);
        }

        /// <summary>
        /// 后台队列处理循环 — 批量执行写入并提交
        /// </summary>
        private void ProcessQueue()
        {
            var batch = new List<Action<Session>>(500);

            while (!_cts.IsCancellationRequested)
            {
                batch.Clear();

                try
                {
                    // 批量拉取，最多 500 条
                    while (batch.Count < 500 && _writeQueue.Reader.TryRead(out var action))
                        batch.Add(action);

                    if (batch.Count > 0)
                    {
                        DateTime start = DateTime.UtcNow;

                        foreach (var action in batch)
                            action(_session);

                        _session.Save(false);
                        _session.Commit();

                        long ms = (DateTime.UtcNow - start).Ticks / TimeSpan.TicksPerMillisecond;
                        if (ms > 100)
                            LogService.Log($"DB 批量写入: {batch.Count} 条, {ms}ms");
                    }
                }
                catch (Exception ex)
                {
                    LogService.Log($"DB 写入异常: {ex.Message}");
                }

                // 避免空转
                Thread.Sleep(1);
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _workerThread.Join(5000);
        }
    }
}
