using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆白名单 MySQL 持久化边界。</summary>
public interface ICarWhiteInfoRepository
{
    /// <summary>按 Java Mapper 条件查询当前有效的白名单档案。</summary>
    Task<IReadOnlyList<CarWhiteInfo>> QueryAsync(CarWhiteInfoQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询白名单及匹配总数。</summary>
    Task<(IReadOnlyList<CarWhiteInfo> Rows, long Total)> QueryPageAsync(
        CarWhiteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键查找；与 Java selectCarWhiteInfoById 一致，不额外过滤软删除。</summary>
    Task<CarWhiteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>事务式插入/更新白名单并应用当前用户审计字段。</summary>
    Task<string> SaveAsync(CarWhiteInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>按主键批量执行 del_flag=1 逻辑删除。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
