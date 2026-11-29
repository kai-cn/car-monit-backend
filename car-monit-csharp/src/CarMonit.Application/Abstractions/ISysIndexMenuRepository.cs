/*
 * @description 定义 sys_index_menu 收藏列表、候选菜单、维护与用户归属约束端口。
 * @author GPT-6
 * @date 2026-11-29 23:20:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>用户常用菜单仓储；所有收藏读写都必须带认证主体 userId。</summary>
public interface ISysIndexMenuRepository
{
    /// <summary>按 Java Mapper 规则读取当前用户可收藏的、已授权可见叶子菜单。</summary>
    Task<(IReadOnlyList<SysIndexMenu> Rows, long Total)> QueryCandidatesAsync(
        SysIndexMenuQuery query, long userId, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);
    /// <summary>读取当前用户最近收藏的最多九个菜单及其前端路径。</summary>
    Task<IReadOnlyList<SysIndexMenu>> FindPinnedAsync(long userId, CancellationToken cancellationToken = default);
    /// <summary>按收藏 UUID 查询当前用户自己的记录；其他用户的 ID 返回 null。</summary>
    Task<SysIndexMenu?> FindByIdAsync(string id, long userId, CancellationToken cancellationToken = default);
    /// <summary>按菜单 ID 替换当前用户已有收藏并新增有效收藏行。</summary>
    Task<int> ReplacePinnedAsync(IReadOnlyList<long> menuIds, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);
    /// <summary>新增或更新当前用户收藏；更新时强制 ID 与 userId 同时匹配。</summary>
    Task<bool> SaveAsync(SysIndexMenu menu, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);
    /// <summary>软删除当前用户自己的收藏；不影响其他用户相同 ID 或其他菜单记录。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, long userId, CancellationToken cancellationToken = default);
}

/// <summary>用户尝试收藏无权访问或不可见的页面菜单。</summary>
/// <param name="message">不包含其他用户资料的拒绝原因。</param>
public sealed class SysIndexMenuForbiddenException(string message) : Exception(message);
