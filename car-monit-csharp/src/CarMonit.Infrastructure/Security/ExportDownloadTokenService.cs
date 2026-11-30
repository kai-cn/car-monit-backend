/*
 * @description 使用独立 HMAC-SHA256 密钥签发 15 分钟用户绑定下载票据，避免 URL 查询参数泄露。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarMonit.Infrastructure.BigScreen;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>用于大屏异步导出的短生命周期下载令牌签发/验证器。</summary>
/// <param name="options">独立下载密钥和 token TTL。</param>
public sealed class ExportDownloadTokenService(IOptions<ExportOrchestrationOptions> options)
{
    private const string HeaderName = "X-Export-Download-Token";
    private readonly ExportOrchestrationOptions _options = options.Value;

    /// <summary>下载令牌请求头名称。</summary>
    public static string TokenHeaderName => HeaderName;

    /// <summary>下载签名有效期秒数。</summary>
    public int TokenTtlSeconds => _options.DownloadTokenTtlSeconds;

    /// <summary>为 taskId 和 userId 生成不可伪造的 HMAC 下载票据。</summary>
    /// <param name="taskId">已归属验证的导出任务。</param>
    /// <param name="userId">下载任务所有者。</param>
    /// <returns>payload.signature 两段式 Base64Url token。</returns>
    public string Sign(string taskId, string userId)
    {
        ValidateInputs(taskId, userId);
        var secret = GetSigningKey();
        var payload = JsonSerializer.SerializeToUtf8Bytes(new TokenPayload(
            taskId, userId, DateTimeOffset.UtcNow.AddSeconds(TokenTtlSeconds).ToUnixTimeSeconds(),
            Convert.ToHexString(RandomNumberGenerator.GetBytes(16))));
        var encoded = Base64Url(payload);
        var signature = HMACSHA256.HashData(secret, Encoding.ASCII.GetBytes(encoded));
        return encoded + "." + Base64Url(signature);
    }

    /// <summary>验证签名、任务 ID、用户 ID 与过期时间。</summary>
    /// <param name="token">下载令牌。</param>
    /// <param name="expectedTaskId">当前 URL 指定的 taskId。</param>
    /// <param name="expectedUserId">当前已登录用户 ID。</param>
    /// <returns>所有绑定均匹配且没有过期时 true。</returns>
    public bool Verify(string token, string expectedTaskId, string expectedUserId)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 4096 ||
            string.IsNullOrWhiteSpace(expectedTaskId) || string.IsNullOrWhiteSpace(expectedUserId))
            return false;
        try
        {
            var parts = token.Split('.');
            if (parts.Length != 2 || parts.Any(string.IsNullOrWhiteSpace)) return false;
            var expected = HMACSHA256.HashData(GetSigningKey(), Encoding.ASCII.GetBytes(parts[0]));
            var supplied = DecodeBase64Url(parts[1]);
            if (supplied.Length != expected.Length ||
                !CryptographicOperations.FixedTimeEquals(expected, supplied)) return false;
            var payload = JsonSerializer.Deserialize<TokenPayload>(DecodeBase64Url(parts[0]));
            return payload is not null &&
                   string.Equals(payload.TaskId, expectedTaskId, StringComparison.Ordinal) &&
                   string.Equals(payload.UserId, expectedUserId, StringComparison.Ordinal) &&
                   payload.ExpiresAtUnixSeconds > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
        catch (Exception exception) when (
            exception is FormatException or JsonException or CryptographicException or InvalidOperationException)
        {
            return false;
        }
    }

    private byte[] GetSigningKey()
    {
        var key = Encoding.UTF8.GetBytes(_options.SigningSecret);
        if (key.Length < 32)
            throw new InvalidOperationException(
                "EXPORT_DOWNLOAD_SECRET 未配置或长度不足 32 字节，无法安全签发导出下载令牌。");
        if (TokenTtlSeconds is <= 0 or > 900)
            throw new InvalidOperationException("导出下载令牌有效期必须在 1 到 900 秒之间。");
        return key;
    }

    private static void ValidateInputs(string taskId, string userId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || taskId.Length > 128 ||
            taskId.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_')))
            throw new ArgumentException("导出任务 ID 无效。", nameof(taskId));
        if (string.IsNullOrWhiteSpace(userId) || userId.Length > 128)
            throw new ArgumentException("用户 ID 无效。", nameof(userId));
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
        return Convert.FromBase64String(base64);
    }

    private sealed record TokenPayload(
        string TaskId,
        string UserId,
        long ExpiresAtUnixSeconds,
        string Nonce);
}
