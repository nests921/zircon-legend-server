using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Server.Envir;

namespace Server.Network.Protocol
{
    /// <summary>
    /// JSON 协议适配器
    /// 将游戏封包转为 {"t":"walk","d":{...}} 的 JSON 格式
    /// 大包（>512B）自动 gzip 压缩
    /// </summary>
    public static class JsonProtocol
    {
        /// <summary>序列化选项：属性命名保持原样（camelCase 已在属性名上处理）</summary>
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        /// <summary>GZip 魔数头部</summary>
        private static readonly byte[] GZipMagic = { 0x1F, 0x8B };

        /// <summary>
        /// 将游戏消息序列化为 JSON 格式
        /// </summary>
        /// <param name="type">消息类型短名，如 "walk", "attack", "move"</param>
        /// <param name="data">消息数据对象</param>
        /// <returns>序列化后的字节数组</returns>
        public static byte[] Serialize(string type, object? data)
        {
            var message = new JsonMessage
            {
                t = type,
                d = data
            };

            string json = JsonSerializer.Serialize(message, JsonOptions);

            if (!Config.EnablePacketCompression)
            {
                return Encoding.UTF8.GetBytes(json);
            }

            byte[] jsonBytes = Encoding.UTF8.GetBytes(json);

            // 超过阈值则压缩
            if (jsonBytes.Length > Config.CompressionThresholdBytes)
            {
                return Compress(jsonBytes);
            }

            return jsonBytes;
        }

        /// <summary>
        /// 从接收到的数据中反序列化 JSON 消息
        /// 自动检测并解压 gzip 压缩数据
        /// </summary>
        public static JsonMessage? Deserialize(byte[] rawData)
        {
            byte[] data = rawData;

            // 检测 gzip 魔数
            if (rawData.Length > 2 && rawData[0] == GZipMagic[0] && rawData[1] == GZipMagic[1])
            {
                data = Decompress(rawData);
            }

            string json = Encoding.UTF8.GetString(data);
            return JsonSerializer.Deserialize<JsonMessage>(json, JsonOptions);
        }

        /// <summary>
        /// 从 JSON 字符串反序列化消息
        /// </summary>
        public static JsonMessage? Deserialize(string json)
        {
            return JsonSerializer.Deserialize<JsonMessage>(json, JsonOptions);
        }

        /// <summary>
        /// 使用 GZip 压缩数据
        /// </summary>
        private static byte[] Compress(byte[] rawData)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.Fastest))
            {
                gzip.Write(rawData, 0, rawData.Length);
            }
            return output.ToArray();
        }

        /// <summary>
        /// 使用 GZip 解压数据
        /// </summary>
        private static byte[] Decompress(byte[] compressedData)
        {
            using var input = new MemoryStream(compressedData);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }
    }

    /// <summary>
    /// JSON 消息结构
    /// t: type — 消息类型短名（如 "walk", "attack"）
    /// d: data — 消息数据（可选）
    /// </summary>
    public class JsonMessage
    {
        /// <summary>消息类型短名</summary>
        public string t { get; set; } = string.Empty;

        /// <summary>消息数据</summary>
        public object? d { get; set; }
    }
}
