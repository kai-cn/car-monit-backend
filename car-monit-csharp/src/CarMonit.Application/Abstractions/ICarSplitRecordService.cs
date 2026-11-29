/*
 * @description 定义拆分流水管理记录查询、分页、保存和删除应用用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>拆分流水应用服务。</summary>
public interface ICarSplitRecordService
{
    /// <summary>按条件查询有效记录。</summary>
    Task<IReadOnlyList<CarSplitRecord>> QueryAsync(CarSplitRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效记录。</summary>
    Task<(IReadOnlyList<CarSplitRecord> Rows, long Total)> QueryPageAsync(CarSplitRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取记录。</summary>
    Task<CarSplitRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>新增或修改记录。</summary>
    Task<string> SaveAsync(CarSplitRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
