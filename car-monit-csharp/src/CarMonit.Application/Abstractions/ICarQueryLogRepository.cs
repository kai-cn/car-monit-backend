using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;

namespace CarMonit.Application.Abstractions;

/// <summary>定义业务查询审计表的参数化 MySQL 持久化边界。</summary>
public interface ICarQueryLogRepository
{
    /// <summary>查询未逻辑删除的审计记录。</summary>
    Task<IReadOnlyList<CarQueryLog>> QueryAsync(CarQueryLogQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询未逻辑删除的审计记录和总数。</summary>
    Task<(IReadOnlyList<CarQueryLog> Rows, long Total)> QueryPageAsync(CarQueryLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取记录，不附加 del_flag 过滤以对齐 Java detail SQL。</summary>
    Task<CarQueryLog?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>新增或修改查询审计记录。</summary>
    Task<string> SaveAsync(CarQueryLog item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>将记录标记为 del_flag=1。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
