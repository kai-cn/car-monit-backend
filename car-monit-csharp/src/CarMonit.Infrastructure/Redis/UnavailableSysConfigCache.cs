/*
 * @description Redis 未启用时禁用参数缓存，业务读写仍回源 MySQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>未启用 Redis 时的参数缓存空实现。</summary>
public sealed class UnavailableSysConfigCache : ISysConfigCache
{
    /// <inheritdoc/>
    public Task<string?> GetAsync(string configKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<string?>(null);
    }

    /// <inheritdoc/>
    public Task SetAsync(string configKey, string value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAsync(string configKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveManyAsync(IReadOnlyList<string> configKeys, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
