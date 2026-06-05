using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Library;
using Library.Network;
using G = Library.Network.GeneralPackets;

namespace Server.Envir
{
    /// <summary>
    /// 网络服务 — 管理 TCP 监听、客户端连接、IP 封禁、流量统计
    /// </summary>
    public static class NetworkService
    {
        public static List<SConnection> Connections = new List<SConnection>();
        public static ConcurrentQueue<SConnection>? NewConnections;
        public static Dictionary<string, DateTime> IPBlocks { get; } = new Dictionary<string, DateTime>();
        public static Dictionary<string, int> IPCount = new Dictionary<string, int>();
        public static bool NetworkStarted { get; set; }

        public static long DBytesSent, DBytesReceived;
        public static long TotalBytesSent, TotalBytesReceived;
        public static long DownloadSpeed, UploadSpeed;

        private static TcpListener? _listener, _userCountListener;

        public static void Start(bool log = true)
        {
            try
            {
                NewConnections = new ConcurrentQueue<SConnection>();

                _listener = new TcpListener(IPAddress.Parse(Config.IPAddress), Config.Port);
                _listener.Start();
                _listener.BeginAcceptTcpClient(Connection, null);

                _userCountListener = new TcpListener(IPAddress.Parse(Config.IPAddress), Config.UserCountPort);
                _userCountListener.Start();
                _userCountListener.BeginAcceptTcpClient(CountConnection, null);

                NetworkStarted = true;
                if (log) LogService.Log("网络已启动.");
            }
            catch (Exception ex)
            {
                NetworkStarted = false;
                LogService.Log(ex);
            }
        }

        public static void Stop(bool log = true)
        {
            TcpListener? expiredListener = _listener;
            TcpListener? expiredUserListener = _userCountListener;

            _listener = null;
            _userCountListener = null;

            expiredListener?.Stop();
            expiredUserListener?.Stop();
            NewConnections = null;

            try
            {
                Packet p = new G.Disconnect { Reason = DisconnectReason.ServerClosing };
                for (int i = Connections.Count - 1; i >= 0; i--)
                    Connections[i].SendDisconnect(p);

                Thread.Sleep(2000);
            }
            catch (Exception ex)
            {
                LogService.Log(ex);
            }

            if (log) LogService.Log("网络已停止.");
        }

        private static void Connection(IAsyncResult result)
        {
            try
            {
                if (_listener == null || !_listener.Server.IsBound) return;

                TcpClient client = _listener.EndAcceptTcpClient(result);
                string ipAddress;

                NetworkStream stream = client.GetStream();

                if (stream.DataAvailable)
                {
                    StreamReader reader = new(stream);

                    string? line = reader.ReadLine();

                    if (line != null && line.StartsWith("PROXY"))
                    {
                        string[] parts = line.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length == 6 && parts[0] == "PROXY" && !string.IsNullOrEmpty(parts[2]))
                            ipAddress = parts[2];
                        else
                            ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];
                    }
                    else
                        ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];
                }
                else
                    ipAddress = client.Client.RemoteEndPoint!.ToString().Split(':')[0];

                DateTime banDate;
                if (!IPBlocks.TryGetValue(ipAddress, out banDate) || banDate < SEnvir.Now)
                {
                    SConnection conn = new SConnection(client, ipAddress);

                    if (conn.Connected)
                        NewConnections!.Enqueue(conn);
                }
                else
                    LogService.Log($"IP黑名单尝试连接：IP={ipAddress} 到期={banDate.ToLocalTime()}");
            }
            catch (Exception ex)
            {
                LogService.Log(ex);
            }
            finally
            {
                ContinueListen();
            }
        }

        private static void ContinueListen()
        {
            while (NewConnections?.Count >= ServerConstants.MaxNewConnectionQueue)
                Thread.Sleep(1);

            if (_listener != null && _listener.Server.IsBound)
                _listener.BeginAcceptTcpClient(Connection, null);
        }

        private static void CountConnection(IAsyncResult result)
        {
            try
            {
                if (_userCountListener == null || !_userCountListener.Server.IsBound) return;

                TcpClient client = _userCountListener.EndAcceptTcpClient(result);

                byte[] data = Encoding.ASCII.GetBytes(string.Format("c;/Zircon/{0}/;", Connections.Count));

                client.Client.BeginSend(data, 0, data.Length, SocketFlags.None, CountConnectionEnd, client);
            }
            catch { /* Dispose 操作可能抛异常，忽略 */ }
            finally
            {
                if (_userCountListener != null && _userCountListener.Server.IsBound)
                    _userCountListener.BeginAcceptTcpClient(CountConnection, null);
            }
        }

        private static void CountConnectionEnd(IAsyncResult result)
        {
            try
            {
                TcpClient? client = result.AsyncState as TcpClient;

                if (client == null) return;

                client.Client.EndSend(result);

                client.Client.Dispose();
            }
            catch { /* Dispose 操作可能抛异常，忽略 */ }
        }
    }
}
