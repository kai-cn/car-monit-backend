/*
 * @description 通过 StackExchange.Redis 存取共享 JSON 状态，并限制缓存值大小。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies StackExchange.Redis 3.3.1
 */
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>基于 StackExchange.Redis 的共享 JSON 缓存实现。</summary>
/// <param name="multiplexer">由依赖注入容器管理的 Redis 多路复用连接。</param>
/// <param name="options">Redis 共享命名空间和容量配置。</param>
public sealed class SharedRedisJsonCache(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : ISharedJsonCache
{
    private readonly RedisSharingOptions _options = options.Value;
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async ValueTask<T?> GetAsync<T>(
        string domain,
        string id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = BuildKey(domain, id);
        var value = await _database.StringGetAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
        return value.IsNull
            ? default
            : SharedRedisJsonSerializer.Deserialize<T>(value.ToString());
    }

    /// <inheritdoc/>
    public async ValueTask SetAsync<T>(
        string domain,
        string id,
        T value,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ttl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ttl), "共享缓存 TTL 必须大于零。");
        }

        var json = SharedRedisJsonSerializer.Serialize(value, _options.MaxSerializedValueBytes);
        var key = BuildKey(domain, id);
        await _database.StringSetAsync(key, json, ttl).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask RemoveAsync(
        string domain,
        string id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = BuildKey(domain, id);
        await _database.KeyDeleteAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private RedisKey BuildKey(string domain, string id) =>
        SharedRedisKey.Create(_options.KeyPrefix, _options.Environment, domain, id);
}
