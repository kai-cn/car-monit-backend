/*
 * @description 使用 Redis Lua 固定窗口计数为多实例导出提交/重试/下载限流。
 * @author GPT-6
 * @date 2026-11-30
 * @dependencies StackExchange.Redis
 */
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Redis;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Security;

/// <summary>对 Redis INCR + EXPIRE 进行 Lua 原子封装的固定窗口限流器。</summary>
/// <param name="multiplexer">共享 Redis 连接。</param>
/// <param name="options">逻辑数据库及环境键前缀。</param>
public sealed class RedisExportRateLimiter(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : IExportRateLimiter
{
    private const string Script = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then
            redis.call('EXPIRE', KEYS[1], ARGV[1])
        end
        return count
        """;

    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);
    private readonly RedisSharingOptions _redis = options.Value;

    /// <inheritdoc/>
    public async Task<bool> TryAcquireAsync(
        string key,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128)
        {
            throw new ArgumentException("限流键无效。", nameof(key));
        }

        if (limit <= 0 || window <= TimeSpan.Zero || window > TimeSpan.FromDays(1))
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "限流次数和窗口必须为正数，窗口最大 1 天。");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var windowSeconds = Math.Max(1L, (long)Math.Ceiling(window.TotalSeconds));
        var bucket = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / windowSeconds;
        var redisKey = $"{_redis.KeyPrefix}:{_redis.Environment}:export:rate:{key}:{bucket}";
        var result = await _database.ScriptEvaluateAsync(
                Script,
                new RedisKey[] { redisKey },
                new RedisValue[] { windowSeconds })
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        var count = (long)result;
        return count <= limit;
    }
}
