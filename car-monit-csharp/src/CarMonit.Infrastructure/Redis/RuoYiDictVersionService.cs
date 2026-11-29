/*
 * @description 移植 Java DictVersionService 的跨节点 Redis INCR 与本地单调降级。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies StackExchange.Redis
 */
using System.Collections.Concurrent;
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>使用 cm:{env}:dict:version:{domain} 版本键主动失效 BigScreen/字典数据缓存。</summary>
/// <param name="multiplexer">共享 Redis 连接。</param>
/// <param name="options">环境和逻辑库设置。</param>
public sealed class RuoYiDictVersionService(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : IDictVersionService
{
    private static readonly TimeSpan VersionLifetime = TimeSpan.FromDays(365);
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);
    private readonly ConcurrentDictionary<string, long> _local = new(StringComparer.Ordinal);
    private readonly string _prefix = $"{options.Value.KeyPrefix}:{options.Value.Environment}:dict:version:";

    /// <inheritdoc/>
    public async Task<long> BumpAsync(string domain, CancellationToken cancellationToken = default)
    {
        ValidateDomain(domain);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var key = _prefix + domain;
            var remote = await _database.StringIncrementAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
            await _database.KeyExpireAsync(key, VersionLifetime).WaitAsync(cancellationToken).ConfigureAwait(false);
            var next = _local.AddOrUpdate(domain, remote, (_, previous) => Math.Max(remote, previous + 1));
            if (next > remote)
            {
                await _database.StringSetAsync(key, next, VersionLifetime).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            return next;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return _local.AddOrUpdate(domain, 1L, (_, previous) => previous + 1);
        }
    }

    private static void ValidateDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain) || domain.Length > 64 ||
            domain.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_'))
            throw new ArgumentException("字典版本域名只允许字母、数字和下划线。", nameof(domain));
    }
}
