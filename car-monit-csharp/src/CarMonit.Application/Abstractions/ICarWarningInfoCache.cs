using System.Text.Json;
using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义 Java car_warning_list、用户预警范围及车辆轨迹历史 Redis 读取边界。</summary>
public interface ICarWarningInfoCache
{
    /// <summary>读取 Java car_warning_list 当前在线 Top-100 快照。</summary>
    Task<IReadOnlyList<CarWarningInfo>?> GetAsync(CancellationToken cancellationToken = default);
    /// <summary>替换在线 Top-100 快照，并设置与 Java 相同的 600 秒有效期。</summary>
    Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default);
    /// <summary>读取用户指定通知方式下的门架/设施范围 ID 列表。</summary>
    Task<IReadOnlyList<string>> GetNoticeRangeIdsAsync(long userId, string noticeType, CancellationToken cancellationToken = default);
    /// <summary>读取车辆历史轨迹；全量键未命中时回退 backend 私有当前页缓存。</summary>
    Task<JsonElement?> GetTrailHistoryAsync(string carNo, CancellationToken cancellationToken = default);
}
