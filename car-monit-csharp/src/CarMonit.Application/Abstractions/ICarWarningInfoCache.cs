using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义 Java car_warning_list Redis 实时预警快照的读写边界。</summary>
public interface ICarWarningInfoCache
{
    /// <summary>读取缓存的当前有效预警集合。</summary>
    Task<IReadOnlyList<CarWarningInfo>?> GetAsync(CancellationToken cancellationToken = default);
    /// <summary>写入当前有效预警集合并设置 600 秒 TTL。</summary>
    Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default);
}
