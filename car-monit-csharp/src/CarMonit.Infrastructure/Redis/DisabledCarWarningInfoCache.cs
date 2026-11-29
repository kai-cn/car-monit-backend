using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Warnings;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时提供无缓存回退实现。</summary>
/// <param name="logger">记录实时预警快照无法共享的诊断信息。</param>
public sealed class DisabledCarWarningInfoCache(ILogger<DisabledCarWarningInfoCache> logger) : ICarWarningInfoCache
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarWarningInfo>?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<CarWarningInfo>?>(null);
    }

    /// <inheritdoc/>
    public Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，car_warning_list Top-100 快照未共享。");
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> GetNoticeRangeIdsAsync(
        long userId, string noticeType, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<string>>([]);
    }

    /// <inheritdoc/>
    public Task<JsonElement?> GetTrailHistoryAsync(string carNo, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<JsonElement?>(null);
    }
}
