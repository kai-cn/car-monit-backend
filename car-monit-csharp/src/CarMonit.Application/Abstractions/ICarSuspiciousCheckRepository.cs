/*
 * @description 定义可疑车辆人工核实子表列表、父记录级替换、保存和软删除边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆人工核实明细仓储接口。</summary>
public interface ICarSuspiciousCheckRepository
{
    /// <summary>根据筛选条件查询有效核实明细。</summary>
    Task<IReadOnlyList<CarSuspiciousCheck>> QueryAsync(CarSuspiciousCheckQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效核实明细。</summary>
    Task<(IReadOnlyList<CarSuspiciousCheck> Rows, long Total)> QueryPageAsync(CarSuspiciousCheckQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取核实明细。</summary>
    Task<CarSuspiciousCheck?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存单条核实明细。</summary>
    Task<string> SaveAsync(CarSuspiciousCheck item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除核实明细。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>按父可疑车辆 ID 物理清理核实明细，仅供同一人工核实事务调用。</summary>
    Task<int> HardDeleteBySuspiciousIdAsync(string suspiciousId, DbConnectionContext context, CancellationToken cancellationToken = default);
}
