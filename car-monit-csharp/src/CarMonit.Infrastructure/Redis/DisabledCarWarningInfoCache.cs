using CarMonit.Application.Abstractions;
using CarMonit.Domain.Warnings;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时返回缓存未命中，使预警服务回源 MySQL。</summary>
/// <param name="logger">缓存不可用告警记录器。</param>
public sealed class DisabledCarWarningInfoCache(ILogger<DisabledCarWarningInfoCache> logger) : ICarWarningInfoCache
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarWarningInfo>?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，car_warning_list 缓存不可用。");
        return Task.FromResult<IReadOnlyList<CarWarningInfo>?>(null);
    }

    /// <inheritdoc/>
    public Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，未写入 car_warning_list 快照。");
        return Task.CompletedTask;
    }
}
