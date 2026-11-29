/*
 * @description Redis 未启用时为当前节点提供单调本地字典版本。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Collections.Concurrent;
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无共享 Redis 时只保证当前进程内版本单调递增。</summary>
public sealed class UnavailableDictVersionService : IDictVersionService
{
    private readonly ConcurrentDictionary<string, long> _versions = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public Task<long> BumpAsync(string domain, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(domain)) throw new ArgumentException("版本域不能为空。", nameof(domain));
        return Task.FromResult(_versions.AddOrUpdate(domain, 1L, (_, previous) => previous + 1));
    }
}
