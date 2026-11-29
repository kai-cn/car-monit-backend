using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义常用路线明细 CRUD 用例。</summary>
public interface ICarRouteDetailService
{
    /// <summary>按条件查询有效路线明细。</summary>
    Task<IReadOnlyList<CarRouteDetail>> QueryAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效路线明细。</summary>
    Task<(IReadOnlyList<CarRouteDetail> Rows, long Total)> QueryPageAsync(CarRouteDetailQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取路线明细，包含逻辑删除行。</summary>
    Task<CarRouteDetail?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存路线明细。</summary>
    Task<string> SaveAsync(CarRouteDetail item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量软删除路线明细。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
