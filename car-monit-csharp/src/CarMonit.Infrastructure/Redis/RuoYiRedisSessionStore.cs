/*
 * @description 使用 Java 既有 login_tokens:{uuid} Redis key 存取 Fastjson 登录会话。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies StackExchange.Redis
 */
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Security;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>兼容 Java Constants.LOGIN_TOKEN_KEY 的 Redis 会话存储。</summary>
/// <param name="multiplexer">共享 Redis multiplexer。</param>
/// <param name="options">Redis 逻辑数据库配置。</param>
public sealed class RuoYiRedisSessionStore(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : IRuoYiSessionStore
{
    private const string RefreshScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
          redis.call('SET', KEYS[1], ARGV[2], 'PX', ARGV[3])
          return 1
        end
        return 0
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
                new RedisValue(Math.Max(1L, (long)ttl.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture))
            ]).WaitAsync(cancellationToken).ConfigureAwait(false);
        return string.Equals(result.ToString(), "1", StringComparison.Ordinal);
    }
}
