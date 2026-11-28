/*
 * @description 验证 Java jjwt 0.9.1 HS512 compact JWT，并提取 login_user_key 会话 UUID。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CarMonit.Infrastructure.Security;

/// <summary>Java RuoYi JWT 格式校验器。</summary>
public static class RuoYiJwtTokenValidator
{
    /// <summary>验证签名、HS512 算法、可选 exp 和 login_user_key claim。</summary>
    /// <param name="token">去除 Bearer 前缀后的 compact JWT。</param>
    /// <param name="secret">Java token.secret 的原始字符串。</param>
    /// <param name="sessionUuid">验证成功后输出的 UUID。</param>
    /// <param name="now">当前时间；仅用于存在 exp claim 的非标准 token。</param>
    /// <returns>JWT 可信且包含合法 login_user_key 时 true。</returns>
    /// <remarks>不会验证 Redis 会话是否有效；调用方必须再查 login_tokens:{uuid} 和 expireTime。</remarks>
    public static bool TryValidate(
        string token,
        string secret,
        out string sessionUuid,
        DateTimeOffset? now = null)
    {
        sessionUuid = "";
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var parts = token.Split('.');
        if (parts.Length != 3 || parts.Any(string.IsNullOrEmpty))
        {
            return false;
        }

        try
        {
            using var header = JsonDocument.Parse(DecodeBase64Url(parts[0]));
            if (!header.RootElement.TryGetProperty("alg", out var algorithm) ||
                algorithm.GetString() != "HS512")
            {
                return false;
            }

            var signingInput = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
            var key = Encoding.UTF8.GetBytes(secret);
            var expectedSignature = HMACSHA512.HashData(key, signingInput);
            var actualSignature = DecodeBase64Url(parts[2]);
            if (actualSignature.Length != expectedSignature.Length ||
                !CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature))
            {
                return false;
            }

            using var payload = JsonDocument.Parse(DecodeBase64Url(parts[1]));
            if (!payload.RootElement.TryGetProperty("login_user_key", out var uuidValue) ||
                uuidValue.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var candidate = uuidValue.GetString();
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            ValidateSessionUuid(candidate);
            if (payload.RootElement.TryGetProperty("exp", out var expiry))
            {
                if (!expiry.TryGetInt64(out var unixSeconds) ||
                    DateTimeOffset.FromUnixTimeSeconds(unixSeconds) <= (now ?? DateTimeOffset.UtcNow))
                {
                    return false;
                }
            }

            sessionUuid = candidate;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>校验 Java fastUUID / UUID 两种会话 ID 形式。</summary>
    /// <param name="uuid">32 位十六进制 fastUUID，或带连字符的标准 UUID。</param>
    /// <exception cref="ArgumentException">UUID 格式无效时抛出。</exception>
    public static void ValidateSessionUuid(string uuid)
    {
        if (!Guid.TryParse(uuid, out _) &&
            !(uuid.Length == 32 && uuid.All(Uri.IsHexDigit)))
        {
            throw new ArgumentException("RuoYi 登录会话 UUID 格式无效。", nameof(uuid));
        }
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
        return Convert.FromBase64String(base64);
    }
}
