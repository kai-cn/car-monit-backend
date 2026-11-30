/*
 * @description Redis 未启用时拒绝读取重点车辆快照，避免地图悄悄显示空数据。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无 Redis 环境的重点车辆快照 fail-closed 实现。</summary>
public sealed class UnavailableCarInfoSnapshotReader : ICarInfoSnapshotReader
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarInfo>?> GetCarListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；无法读取 Java car_list 地图快照。");
    }
}
