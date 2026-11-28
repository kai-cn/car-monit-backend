/*
 * @description 将跨服务共享的小对象序列化为 camelCase JSON 字符串并强制容量上限。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 共享 JSON 协议的序列化器。</summary>
public static class SharedRedisJsonSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>序列化共享值并验证 UTF-8 字节数。</summary>
    /// <typeparam name="T">值类型。</typeparam>
    /// <param name="value">待序列化对象，不可为 null。</param>
    /// <param name="maxBytes">允许的最大 UTF-8 字节数。</param>
    /// <returns>camelCase JSON 字符串。</returns>
    /// <exception cref="ArgumentNullException">value 为 null 时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">maxBytes 非正数或序列化结果超过上限时抛出。</exception>
    public static string Serialize<T>(T value, int maxBytes)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        }

        var json = JsonSerializer.Serialize(value, Options);
        if (Encoding.UTF8.GetByteCount(json) > maxBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value), $"共享 Redis JSON 值不能超过 {maxBytes} 个 UTF-8 字节。");
        }

        return json;
    }

    /// <summary>把 Redis JSON 字符串反序列化为指定类型。</summary>
    /// <typeparam name="T">目标对象类型。</typeparam>
    /// <param name="json">有效 JSON 字符串。</param>
    /// <returns>反序列化结果；JSON null 时返回 null。</returns>
    /// <exception cref="System.Text.Json.JsonException">JSON 无效或不能转换为目标类型时抛出。</exception>
    public static T? Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options);
}
