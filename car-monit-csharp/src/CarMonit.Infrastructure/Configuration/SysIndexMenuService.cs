/*
 * @description 实现 Java SysIndexMenuService 的候选菜单、最多九项收藏及收藏维护用例。
 * @author GPT-6
 * @date 2026-11-29 23:25:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>当前登录用户常用菜单服务。</summary>
/// <param name="repository">按 userId 实施授权和收藏归属过滤的仓储。</param>
public sealed class SysIndexMenuService(ISysIndexMenuRepository repository) : ISysIndexMenuService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysIndexMenu> Rows, long Total)> QueryCandidatesAsync(
        SysIndexMenuQuery query, long userId, int pageNum, int pageSize,
        CancellationToken cancellationToken = default)
    {
        EnsureUser(userId);
        return repository.QueryCandidatesAsync(
            query, userId, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 10_000), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysIndexMenu>> FindPinnedAsync(long userId, CancellationToken cancellationToken = default)
    {
        EnsureUser(userId);
        return repository.FindPinnedAsync(userId, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<SysIndexMenu?> FindByIdAsync(string id, long userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        EnsureUser(userId);
        return repository.FindByIdAsync(id, userId, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<int> ReplacePinnedAsync(
        IReadOnlyList<long> menuIds, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menuIds);
        EnsureUser(userId);
        var ids = menuIds.Where(id => id > 0).Distinct().ToArray();
        return repository.ReplacePinnedAsync(ids, userId, epsId, tenantId, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> SaveAsync(
        SysIndexMenu menu, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        EnsureUser(userId);
        if (string.IsNullOrWhiteSpace(menu.Id) && menu.MenuId is not > 0)
            throw new ArgumentException("新增常用菜单必须提供 menuId。", nameof(menu.MenuId));
        if (!string.IsNullOrWhiteSpace(menu.Id) && menu.Id.Length > 64)
            throw new ArgumentException("收藏记录 ID 格式无效。", nameof(menu.Id));
        return repository.SaveAsync(menu, userId, epsId, tenantId, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<int> DeleteAsync(
        IReadOnlyList<string> ids, long userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        EnsureUser(userId);
        return repository.DeleteAsync(ids, userId, cancellationToken);
    }

    private static void EnsureUser(long userId)
    {
        if (userId <= 0) throw new UnauthorizedAccessException("登录会话缺少有效 userId。");
    }
}
