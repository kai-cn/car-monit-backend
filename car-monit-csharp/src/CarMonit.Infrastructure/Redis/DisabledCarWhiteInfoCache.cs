using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时返回缓存未命中，并允许业务库查询继续工作。</summary>
/// <param name="logger">缓存不可用告警日志。</param>
public sealed class DisabledCarWhiteInfoCache(ILogger<DisabledCarWhiteInfoCache> logger) : ICarWhiteInfoCache
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarWhiteInfo>?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，white_car_list 快照读取不可用。");
        return Task.FromResult<IReadOnlyList<CarWhiteInfo>?>(null);
    }

    /// <inheritdoc/>
    public Task SetAsync(IReadOnlyList<CarWhiteInfo> items, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，未写入 Java white_car_list 共享快照。");
        return Task.CompletedTask;
    }
}
