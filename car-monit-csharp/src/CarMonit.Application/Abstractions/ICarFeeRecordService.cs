using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义收费关联记录查询、保存和删除用例。</summary>
public interface ICarFeeRecordService
{
    /// <summary>按条件查询当前有效记录。</summary>
    Task<IReadOnlyList<CarFeeRecord>> QueryAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页读取当前有效记录。</summary>
    Task<(IReadOnlyList<CarFeeRecord> Rows, long Total)> QueryPageAsync(CarFeeRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取记录详情，包括已软删除行。</summary>
    Task<CarFeeRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存记录并返回数据库主键。</summary>
    Task<string> SaveAsync(CarFeeRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除记录。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
