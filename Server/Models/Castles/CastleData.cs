using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zircon.Server.Models.Castles
{
    /// <summary>
    /// System.Drawing.Point JSON 序列化转换器
    /// </summary>
    internal sealed class PointJsonConverter : JsonConverter<Point>
    {
        public override Point Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("Point must be a JSON object");

            int x = 0, y = 0;
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject) break;
                if (reader.TokenType != JsonTokenType.PropertyName)
                    throw new JsonException("Expected property name");

                string prop = reader.GetString()!.ToLowerInvariant();
                reader.Read();

                switch (prop)
                {
                    case "x": x = reader.GetInt32(); break;
                    case "y": y = reader.GetInt32(); break;
                    default: reader.Skip(); break;
                }
            }

            return new Point(x, y);
        }

        public override void Write(Utf8JsonWriter writer, Point value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("x", value.X);
            writer.WriteNumber("y", value.Y);
            writer.WriteEndObject();
        }
    }

    /// <summary>
    /// 城堡定义 — 从 JSON 配置加载
    /// </summary>
    public sealed class CastleDefinition
    {
        public int CastleId { get; init; }
        public string Name { get; init; } = "";
        public string MapFileName { get; init; } = "";
        public List<CastleGate> Gates { get; init; } = new();
        public Point PalaceStatueLocation { get; init; }
        public Point DefenderSpawn { get; init; }
        public Point AttackerSpawn { get; init; }
        public List<SiegeSchedule> Schedules { get; init; } = new();
        public List<int> TaxableMapIndices { get; init; } = new();
        public float GuildTaxPercent { get; init; } = 70f;
    }

    /// <summary>
    /// 城门数据
    /// </summary>
    public sealed class CastleGate
    {
        public Point Location { get; init; }
        public int MaxHP { get; init; } = 100000;
        public int CurrentHP { get; set; }
        public bool IsDestroyed => CurrentHP <= 0;
    }

    /// <summary>
    /// 攻城日程
    /// </summary>
    public sealed class SiegeSchedule
    {
        public DayOfWeek DayOfWeek { get; init; }
        public int Hour { get; init; } = 20;
        public int Minute { get; init; } = 0;
    }

    /// <summary>
    /// 攻城阶段
    /// </summary>
    public enum SiegePhase
    {
        Declared,
        GatePhase,
        InnerCityPhase,
        PalaceStatue,
        Finished
    }
}
