/*
 * @description 兼容 Java login_tokens、captcha_codes、pwd_err_cnt Redis 登录键。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies StackExchange.Redis
 */
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Security;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace CarMonit.Infrastructure.Redis;

/// <summary>兼容 Java Constants.LOGIN_TOKEN_KEY 与 CacheConstants 登录状态键的 Redis 存储。</summary>
/// <param name="multiplexer">共享 Redis multiplexer。</param>
/// <param name="options">Redis 逻辑数据库配置。</param>
public sealed class RuoYiRedisSessionStore(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : IRuoYiSessionStore, IRuoYiLoginStateStore
{
    private const string RefreshScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
          redis.call('SET', KEYS[1], ARGV[2], 'PX', ARGV[3])
          return 1
        end
        return 0
        """;
    private const string ConsumeScript = """
        local value = redis.call('GET', KEYS[1])
        if value then redis.call('DEL', KEYS[1]) end
        return value
        """;
    private const string IncrementWithExpiryScript = """
        local count = redis.call('INCR', KEYS[1])
        redis.call('PEXPIRE', KEYS[1], ARGV[1])
        return count
        """;

    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default)
    {
        RuoYiJwtTokenValidator.ValidateSessionUuid(uuid);
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync($"login_tokens:{uuid}")
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        return value.IsNull ? null : value.ToString();
    }

    /// <inheritdoc/>
    public async Task<bool> CreateAsync(
        string uuid, string json, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        RuoYiJwtTokenValidator.ValidateSessionUuid(uuid);
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
        cancellationToken.ThrowIfCancellationRequested();
        return await _database.StringSetAsync(
            $"login_tokens:{uuid}", json, ttl, When.NotExists)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(string uuid, CancellationToken cancellationToken = default)
    {
        RuoYiJwtTokenValidator.ValidateSessionUuid(uuid);
        cancellationToken.ThrowIfCancellationRequested();
        return await _database.KeyDeleteAsync($"login_tokens:{uuid}")
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> TryRefreshAsync(
        string uuid, string expectedJson, string updatedJson,
        TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        RuoYiJwtTokenValidator.ValidateSessionUuid(uuid);
        ArgumentNullException.ThrowIfNull(expectedJson);
        ArgumentNullException.ThrowIfNull(updatedJson);
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _database.ScriptEvaluateAsync(
            RefreshScript,
            [new RedisKey($"login_tokens:{uuid}")],
            [
                new RedisValue(expectedJson),
                new RedisValue(updatedJson),
                new RedisValue(Math.Max(1L, (long)ttl.TotalMilliseconds)
                    .ToString(System.Globalization.CultureInfo.InvariantCulture))
            ]).WaitAsync(cancellationToken).ConfigureAwait(false);
        return string.Equals(result.ToString(), "1", StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public async Task<string?> ConsumeCaptchaAsync(
        string uuid, CancellationToken cancellationToken = default)
    {
        ValidateRedisSuffix(uuid, nameof(uuid));
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _database.ScriptEvaluateAsync(
            ConsumeScript, [new RedisKey($"captcha_codes:{uuid}")])
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (result.IsNull) return null;
        var raw = result.ToString();
        // Java FastJson2JsonRedisSerializer 对 String 使用 JSON 字符串字面量（带引号）。
        try { return JsonSerializer.Deserialize<string>(raw) ?? raw; }
        catch (JsonException) { return raw; }
    }

    /// <inheritdoc/>
    public async Task<bool> CreateCaptchaAsync(
        string uuid, string answer, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        ValidateRedisSuffix(uuid, nameof(uuid));
        ArgumentException.ThrowIfNullOrWhiteSpace(answer);
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
        cancellationToken.ThrowIfCancellationRequested();
        return await _database.StringSetAsync(
            $"captcha_codes:{uuid}", JsonSerializer.Serialize(answer), ttl, When.NotExists)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<long> GetPasswordFailureCountAsync(
        string username, CancellationToken cancellationToken = default)
    {
        ValidateRedisSuffix(username, nameof(username));
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync($"pwd_err_cnt:{username}")
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        return value.IsNull || !long.TryParse(value.ToString(), out var count) ? 0L : count;
    }

    /// <inheritdoc/>
    public async Task<long> IncrementPasswordFailureCountAsync(
        string username, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        ValidateRedisSuffix(username, nameof(username));
        if (ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
        cancellationToken.ThrowIfCancellationRequested();
        var result = await _database.ScriptEvaluateAsync(
            IncrementWithExpiryScript,
            [new RedisKey($"pwd_err_cnt:{username}")],
            [new RedisValue(Math.Max(1L, (long)ttl.TotalMilliseconds)
                .ToString(System.Globalization.CultureInfo.InvariantCulture))])
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        return long.TryParse(result.ToString(), out var count) ? count : 0L;
    }

    /// <inheritdoc/>
    public async Task ResetPasswordFailureCountAsync(
        string username, CancellationToken cancellationToken = default)
    {
        ValidateRedisSuffix(username, nameof(username));
        cancellationToken.ThrowIfCancellationRequested();
        await _database.KeyDeleteAsync($"pwd_err_cnt:{username}")
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateRedisSuffix(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 256)
            throw new ArgumentException("Redis 登录状态键后缀必须为 1 到 256 个字符。", parameterName);
    }
}
