using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义预警车辆 MySQL 读写边界。</summary>
public interface ICarWarningInfoRepository
{
    /// <summary>按 Java CarWarningInfoMapper 筛选预警记录。</summary>
    Task<IReadOnlyList<CarWarningInfo>> QueryAsync(CarWarningInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>按筛选条件分页查询预警记录。</summary>
    Task<(IReadOnlyList<CarWarningInfo> Rows, long Total)> QueryPageAsync(
        CarWarningInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取详情，包含较大的 track_josn 字段。</summary>
    Task<CarWarningInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>查询当天有效车辆的最新预警 Top-N，用于构建 car_warning_list。</summary>
    Task<IReadOnlyList<CarWarningInfo>> QueryActiveTopAsync(
        string currentDate, int limit, CancellationToken cancellationToken = default);
    /// <summary>事务式新增/更新预警记录。</summary>
    Task<string> SaveAsync(CarWarningInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除预警记录。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>按轨迹 ID 集合硬删除关联预警，用于轨迹数据补偿/重建。</summary>
    Task<int> HardDeleteByTrackIdsAsync(IReadOnlyList<string> trackIds, CancellationToken cancellationToken = default);
}
