/*
 * @description 生成 Java/C#/Go 共享的 cm:{env}:{domain}:{id} Redis 键名。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Infrastructure.Redis;

/// <summary>跨服务共享 Redis 键的确定性命名规则。</summary>
public static class SharedRedisKey
{
    /// <summary>按环境、业务域和对象标识生成共享键。</summary>
    /// <param name="prefix">固定前缀，默认 cm。</param>
    /// <param name="environment">环境名，例如 prod。</param>
    /// <param name="domain">共享域名，例如 dictionary、config 或 watermark。</param>
    /// <param name="id">对象标识；不允许冒号、空白或控制字符。</param>
    /// <returns>prefix:environment:domain:id 形式的 UTF-8 Redis 键。</returns>
    /// <exception cref="ArgumentException">任一分段为空、包含分隔符/空白控制字符或长度超限时抛出。</exception>
    public static string Create(string prefix, string environment, string domain, string id)
    {
        ValidateSegment(prefix, nameof(prefix), maxLength: 32, asciiOnly: true);
        ValidateSegment(environment, nameof(environment), maxLength: 32, asciiOnly: true);
        ValidateSegment(domain, nameof(domain), maxLength: 64, asciiOnly: true);
        ValidateSegment(id, nameof(id), maxLength: 128, asciiOnly: false);

        var key = $"{prefix}:{environment}:{domain}:{id}";
        if (key.Length > 250)
        {
            throw new ArgumentException("Redis 共享键长度不能超过 250 个字符。", nameof(id));
        }

        return key;
    }

    private static void ValidateSegment(
        string value,
        string parameterName,
        int maxLength,
        bool asciiOnly)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength ||
            value.Contains(':') || value.Any(char.IsControl) || value.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("Redis 键分段为空或包含非法字符。", parameterName);
        }

        if (asciiOnly && value.Any(character =>
                !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')))
        {
            throw new ArgumentException("Redis 前缀、环境和域名仅允许字母、数字、点、下划线和连字符。", parameterName);
        }
    }
}
