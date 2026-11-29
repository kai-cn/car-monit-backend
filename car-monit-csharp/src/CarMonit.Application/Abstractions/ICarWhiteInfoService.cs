using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义白名单管理和通知模块快照读取用例。</summary>
public interface ICarWhiteInfoService
{
    /// <summary>按字段筛选当前有效白名单。</summary>
    /// <param name="query">Java CarWhiteInfoMapper 查询字段。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>当前有效白名单列表。</returns>
    Task<IReadOnlyList<CarWhiteInfo>> QueryAsync(CarWhiteInfoQuery query, CancellationToken cancellationToken = default);

    /// <summary>分页读取当前有效白名单。</summary>
    /// <param name="query">Java CarWhiteInfoMapper 查询字段。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">页容量；实现限制为 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>当前页和匹配总数。</returns>
    Task<(IReadOnlyList<CarWhiteInfo> Rows, long Total)> QueryPageAsync(
        CarWhiteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按主键读取白名单详情。</summary>
    /// <param name="id">白名单主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>未找到返回 null；按 Java Mapper 详情查询行为不强制过滤软删除。</returns>
    Task<CarWhiteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>保存白名单；MySQL 提交后重建 Java white_car_list 缓存。</summary>
    /// <param name="item">白名单档案。</param>
    /// <param name="userId">当前登录用户 ID。</param>
    /// <param name="epsId">当前单位 ID。</param>
    /// <param name="tenantId">当前租户 ID。</param>
    /// <param name="cancellationToken">数据库及缓存操作取消信号。</param>
    /// <returns>保存的白名单 ID。</returns>
    Task<string> SaveAsync(CarWhiteInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);

    /// <summary>批量软删除白名单并刷新 Redis 整体快照。</summary>
    /// <param name="ids">白名单主键集合。</param>
    /// <param name="cancellationToken">数据库及缓存操作取消信号。</param>
    /// <returns>受影响的数据库记录数。</returns>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);

    /// <summary>读取通知模块使用的快照；缓存未命中时回源并回填缓存。</summary>
    /// <param name="cancellationToken">Redis 和数据库查询取消信号。</param>
    /// <returns>完整有效的白名单记录集合。</returns>
    Task<IReadOnlyList<CarWhiteInfo>> GetCachedListAsync(CancellationToken cancellationToken = default);
}
