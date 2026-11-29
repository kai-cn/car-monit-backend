/*
 * @description 定义 car_route_info 常用路线主档的 MySQL 持久化边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>常用路线主档 Repository 接口。</summary>
public interface ICarRouteInfoRepository
{
    /// <summary>按 Java Mapper 条件查询有效路线主档。</summary>
    Task<IReadOnlyList<CarRouteInfo>> QueryAsync(CarRouteInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效路线主档并返回匹配总数。</summary>
    Task<(IReadOnlyList<CarRouteInfo> Rows, long Total)> QueryPageAsync(CarRouteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取记录；Java selectById 不额外排除逻辑删除行。</summary>
    Task<CarRouteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>事务式新增或修改常用路线。</summary>
    Task<string> SaveAsync(CarRouteInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除常用路线。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
