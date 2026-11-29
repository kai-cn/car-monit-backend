/*
 * @description 定义 Java ISysIndexMenuService 的当前用户常用菜单查询和维护用例。
 * @author GPT-6
 * @date 2026-11-29 23:20:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>用户常用菜单业务服务。</summary>
public interface ISysIndexMenuService
{
    /// <summary>分页查询当前用户可收藏的已授权可见叶子菜单。</summary>
    Task<(IReadOnlyList<SysIndexMenu> Rows, long Total)> QueryCandidatesAsync(
        SysIndexMenuQuery query, long userId, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>返回当前用户最近收藏的最多九个菜单。</summary>
    Task<IReadOnlyList<SysIndexMenu>> FindPinnedAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>读取当前用户自己的收藏详情。</summary>
    Task<SysIndexMenu?> FindByIdAsync(string id, long userId, CancellationToken cancellationToken = default);

    /// <summary>替换当前用户常用菜单集合；只接受已授权、可见的叶子页面菜单。</summary>
    Task<int> ReplacePinnedAsync(IReadOnlyList<long> menuIds, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>新增或更新当前用户的单个收藏记录。</summary>
    Task<bool> SaveAsync(SysIndexMenu menu, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>按 ID 批量软删除当前用户自己的收藏。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, long userId, CancellationToken cancellationToken = default);
}
