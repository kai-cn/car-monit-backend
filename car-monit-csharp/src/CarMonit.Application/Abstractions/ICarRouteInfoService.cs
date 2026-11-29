/*
 * @description 定义常用路线管理 CRUD 和分页查询用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>常用路线主档应用服务接口。</summary>
public interface ICarRouteInfoService
{
    /// <summary>按筛选条件查询有效路线。</summary>
    Task<IReadOnlyList<CarRouteInfo>> QueryAsync(CarRouteInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效路线。</summary>
    Task<(IReadOnlyList<CarRouteInfo> Rows, long Total)> QueryPageAsync(CarRouteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取路线，包括 Java selectById 可返回的软删除行。</summary>
    Task<CarRouteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>保存常用路线。</summary>
    Task<string> SaveAsync(CarRouteInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除路线。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
