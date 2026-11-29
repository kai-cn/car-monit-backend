/*
 * @description 定义 sys_post 与 sys_user_post 岗位持久化访问端口。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>岗位管理数据仓储；数据库实现位于 Infrastructure 层。</summary>
public interface ISysPostRepository
{
    /// <summary>按筛选条件分页读取岗位并返回总数。</summary>
    /// <param name="query">岗位编码、名称和状态筛选条件。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">数据库取消信号。</param>
    /// <returns>当前页岗位和匹配总数。</returns>
    Task<(IReadOnlyList<SysPost> Rows, long Total)> QueryAsync(
        SysPostQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>读取所有符合条件的岗位，供 Java 兼容的全量 Excel 导出使用。</summary>
    /// <param name="query">岗位筛选条件。</param>
    /// <param name="cancellationToken">数据库取消信号。</param>
    /// <returns>满足筛选条件的完整岗位集合。</returns>
    Task<IReadOnlyList<SysPost>> QueryAllAsync(SysPostQuery query, CancellationToken cancellationToken = default);

    /// <summary>读取全部岗位选项，不附加列表筛选条件。</summary>
    /// <param name="cancellationToken">数据库取消信号。</param>
    /// <returns>岗位选项集合。</returns>
    Task<IReadOnlyList<SysPost>> FindAllAsync(CancellationToken cancellationToken = default);

    /// <summary>按岗位主键读取单条记录。</summary>
    Task<SysPost?> FindByIdAsync(long postId, CancellationToken cancellationToken = default);

    /// <summary>按岗位名称精确查找，用于保留 Java 全表唯一性检查。</summary>
    Task<SysPost?> FindByNameAsync(string postName, CancellationToken cancellationToken = default);

    /// <summary>按岗位编码精确查找，用于保留 Java 全表唯一性检查。</summary>
    Task<SysPost?> FindByCodeAsync(string postCode, CancellationToken cancellationToken = default);

    /// <summary>读取用户当前已分配的岗位主键。</summary>
    Task<IReadOnlyList<long>> FindPostIdsByUserAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>新增岗位并返回数据库自增主键。</summary>
    Task<long> InsertAsync(SysPost post, CancellationToken cancellationToken = default);

    /// <summary>更新岗位资料。</summary>
    Task<bool> UpdateAsync(SysPost post, CancellationToken cancellationToken = default);

    /// <summary>在单一事务内检查用户关联并批量删除岗位。</summary>
    /// <param name="postIds">去重后的正数岗位主键。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>实际删除的岗位记录数。</returns>
    /// <exception cref="InvalidOperationException">岗位仍被用户引用时抛出，事务整体回滚。</exception>
    Task<int> DeleteAsync(IReadOnlyList<long> postIds, CancellationToken cancellationToken = default);
}
