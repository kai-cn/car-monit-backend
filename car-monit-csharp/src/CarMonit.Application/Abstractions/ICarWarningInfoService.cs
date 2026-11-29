using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆预警 CRUD、Redis 快照、通知提示和轨迹详情拼装用例。</summary>
public interface ICarWarningInfoService
{
    /// <summary>分页查询预警记录。</summary>
    Task<(IReadOnlyList<CarWarningInfo> Rows, long Total)> QueryPageAsync(
        CarWarningInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取详情并从车辆轨迹缓存提取服务区/收费站路径点。</summary>
    Task<CarWarningInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>新增或修改预警记录，审计字段来自当前已认证用户。</summary>
    Task<string> SaveAsync(CarWarningInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除预警记录。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>按轨迹 ID 硬删除预警记录。</summary>
    Task<int> DeleteByTrackIdsAsync(IReadOnlyList<string> trackIds, CancellationToken cancellationToken = default);
    /// <summary>刷新 car_warning_list 当前在线 Top-100 快照。</summary>
    Task UpdateRedisWarningListAsync(CancellationToken cancellationToken = default);
    /// <summary>读取 car_warning_list；缓存未命中时回源 MySQL，并设置 600 秒 TTL。</summary>
    Task<IReadOnlyList<CarWarningInfo>> GetRedisWarningListAsync(CancellationToken cancellationToken = default);
    /// <summary>对缓存 Top-100 进行路段/设施/车牌/逃费类型过滤，并计算 needToWarnStr。</summary>
    Task<IReadOnlyList<CarWarningInfo>> SelectLiveListAsync(
        CarWarningLiveQuery query, long userId, CancellationToken cancellationToken = default);
}
