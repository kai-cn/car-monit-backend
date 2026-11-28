using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CarMonit.Domain.Serialization;

/// <summary>Java BasePlusEntityInputNew uses yyyy-MM-dd HH:mm:ss for audit timestamps.</summary>
public sealed class JavaTimestampJsonConverter : JsonConverter<DateTime?>
{
    private const string Format = "yyyy-MM-dd HH:mm:ss";

    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType != JsonTokenType.String ||
            !DateTime.TryParseExact(reader.GetString(), Format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
            throw new JsonException($"Timestamp must use format {Format}.");
        return DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteStringValue(value.Value.ToString(Format, CultureInfo.InvariantCulture));
    }
}
