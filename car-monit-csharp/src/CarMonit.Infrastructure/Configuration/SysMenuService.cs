/*
 * @description 实现 Java SysMenuServiceImpl 的用户菜单列表、详情、树选择及角色授权回显。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统菜单读取与树构建服务。</summary>
/// <param name="repository">sys_menu 与 sys_role_menu 数据仓储。</param>
public sealed class SysMenuService(ISysMenuRepository repository) : ISysMenuService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysMenu>> QueryAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, userId, cancellationToken);

    /// <inheritdoc/>
    public Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(menuId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysMenuTreeSelect>> BuildTreeSelectAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default)
    {
        var menus = await repository.QueryAsync(query, userId, cancellationToken).ConfigureAwait(false);
        var tree = SysMenuTreeBuilder.BuildTree(menus);
        return SysMenuTreeBuilder.BuildTreeSelect(tree);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<long> CheckedKeys, IReadOnlyList<SysMenuTreeSelect> Menus)> BuildRoleTreeAsync(
        long roleId, long userId, CancellationToken cancellationToken = default)
    {
        if (roleId <= 0) throw new ArgumentOutOfRangeException(nameof(roleId));
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        var menus = await repository.QueryAsync(new SysMenuQuery(), userId, cancellationToken).ConfigureAwait(false);
        var checkedKeys = await repository.FindMenuIdsByRoleAsync(roleId, cancellationToken).ConfigureAwait(false);
        return (checkedKeys, SysMenuTreeBuilder.BuildTreeSelect(SysMenuTreeBuilder.BuildTree(menus)));
    }
}
