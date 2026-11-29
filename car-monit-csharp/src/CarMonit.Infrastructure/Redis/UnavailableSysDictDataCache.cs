/*
 * @description Redis 未启用时禁用字典缓存，字典查询持续回源 MySQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Redis;

/// <summary>字典缓存不可用时的空实现。</summary>
public sealed class UnavailableSysDictDataCache : ISysDictDataCache
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysDictData>?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<SysDictData>?>(null);
    }

    /// <inheritdoc/>
    public Task SetAsync(string key, IReadOnlyList<SysDictData> values, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveManyAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
