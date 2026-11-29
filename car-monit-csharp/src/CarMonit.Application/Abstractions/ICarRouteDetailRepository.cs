using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义 car_route_detail 路线快照的 MySQL 持久化边界。</summary>
public interface ICarRouteDetailRepository
{
    /// <summary>按 Java Mapper 字段条件查询当前有效路线明细。</summary>
    Task<IReadOnlyList<CarRouteDetail>> QueryAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询当前有效路线明细和匹配总数。</summary>
    Task<(IReadOnlyList<CarRouteDetail> Rows, long Total)> QueryPageAsync(CarRouteDetailQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取路线明细；原 Java SQL 不额外过滤逻辑删除行。</summary>
    Task<CarRouteDetail?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>事务式新增或修改路线快照。</summary>
    Task<string> SaveAsync(CarRouteDetail item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除路线快照。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
