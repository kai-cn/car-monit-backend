/**
 * @description 复现 Java 基础实体 yyyy-MM-dd HH:mm:ss 的 JSON 时间字符串格式。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies System.Text.Json
 */
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CarMonit.Domain.Serialization;

/// <summary>
/// 将可空 DateTime 与 Java 时间字符串互相转换。
/// </summary>
/// <remarks>
/// 不将未声明时区的 Java Timestamp 假定为 UTC；读入后标记为 Unspecified，待 API 差分验证时区口径。
/// </remarks>
public sealed class JavaTimestampJsonConverter : JsonConverter<DateTime?>
{
    private const string Format = "yyyy-MM-dd HH:mm:ss";

    /// <inheritdoc/>
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.String ||
            !DateTime.TryParseExact(reader.GetString(), Format, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
        {
            throw new JsonException($"Timestamp must use format {Format}.");
        }

        return DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(value.Value.ToString(Format, CultureInfo.InvariantCulture));
    }
}
