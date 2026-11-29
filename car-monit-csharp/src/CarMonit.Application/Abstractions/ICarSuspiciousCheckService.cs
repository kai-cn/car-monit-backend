/*
 * @description 定义人工核实明细查询、CRUD 和父记录级事务清理用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆人工核实明细应用服务接口。</summary>
public interface ICarSuspiciousCheckService
{
    /// <summary>查询可疑车辆人工核实明细。</summary>
    Task<IReadOnlyList<CarSuspiciousCheck>> QueryAsync(CarSuspiciousCheckQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询人工核实明细。</summary>
    Task<(IReadOnlyList<CarSuspiciousCheck> Rows, long Total)> QueryPageAsync(CarSuspiciousCheckQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 查询单条人工核实明细。</summary>
    Task<CarSuspiciousCheck?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存人工核实明细。</summary>
    Task<string> SaveAsync(CarSuspiciousCheck item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除人工核实明细。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>在指定父可疑车辆业务事务中物理删除其旧核实明细。</summary>
    Task<int> DeleteBySuspiciousIdAsync(string suspiciousId, DbConnectionContext context, CancellationToken cancellationToken = default);
}
