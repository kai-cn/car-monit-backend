/*
 * @description 定义可疑车辆当前库/历史库查询、详情和 CRUD 持久化边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆主档仓储接口。</summary>
public interface ICarSuspiciousRepository
{
    /// <summary>查询当前可疑车辆；仅返回 del_flag=0 行。</summary>
    Task<IReadOnlyList<CarSuspicious>> QueryAsync(CarSuspiciousQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询当前可疑车辆。</summary>
    Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryPageAsync(CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 查询当前记录详情，额外加载 track_josn。</summary>
    Task<CarSuspicious?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>按条件查询历史归档表 car_suspicious_back。</summary>
    Task<IReadOnlyList<CarSuspicious>> QueryHistoryAsync(CarSuspiciousQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询历史归档记录并返回总数。</summary>
    Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryHistoryPageAsync(CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 查询历史详情。</summary>
    Task<CarSuspicious?> FindHistoryByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>查询大屏可疑车 Top 10。</summary>
    Task<IReadOnlyList<CarSuspicious>> QueryTop10Async(CancellationToken cancellationToken = default);
    /// <summary>事务式新增或更新候选可疑车辆记录。</summary>
    Task<string> SaveAsync(CarSuspicious item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除当前库可疑记录。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}

/// <summary>可疑车辆主档应用服务。</summary>
public interface ICarSuspiciousService
{
    /// <summary>查询当前可疑车辆。</summary>
    Task<IReadOnlyList<CarSuspicious>> QueryAsync(CarSuspiciousQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询当前可疑车辆。</summary>
    Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryPageAsync(CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>根据车牌查询当前可疑车辆，并强制空车牌返回空结果。</summary>
    Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryByPlatePageAsync(CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>查询可疑车辆详情。</summary>
    Task<CarSuspicious?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>查询历史列表。</summary>
    Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryHistoryPageAsync(CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>查询历史详情。</summary>
    Task<CarSuspicious?> FindHistoryByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>查询大屏可疑车辆 Top 10。</summary>
    Task<IReadOnlyList<CarSuspicious>> QueryTop10Async(CancellationToken cancellationToken = default);
    /// <summary>新增或编辑可疑车辆候选记录。</summary>
    Task<string> SaveAsync(CarSuspicious item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
