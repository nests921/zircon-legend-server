namespace Server.Envir
{
    public static class GameMetrics
    {
        public static long ObjectsProcessed;
        public static int OnlinePlayers => SEnvir.Players.Count;
        public static long GCMemory => GC.GetTotalMemory(false);
        public static int Gen0GC => GC.CollectionCount(0);
        public static int Gen1GC => GC.CollectionCount(1);
        public static int Gen2GC => GC.CollectionCount(2);
        public static long BytesSentPerSec => NetworkService.UploadSpeed;
        public static long BytesReceivedPerSec => NetworkService.DownloadSpeed;
        public static int ConnectionCount => NetworkService.Connections.Count;
    }
}
