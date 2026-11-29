/*
 * @description 实现 Java SysMenuServiceImpl 的用户菜单列表、树构建和菜单维护规则。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统菜单读取、树构建和写入服务。</summary>
/// <param name="repository">sys_menu 与 sys_role_menu 数据仓储。</param>
public sealed class SysMenuService(ISysMenuRepository repository) : ISysMenuService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysMenu>> QueryAsync(SysMenuQuery query, long userId, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, userId, cancellationToken);

    /// <inheritdoc/>
    public Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(menuId, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysMenuTreeSelect>> BuildTreeSelectAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default)
    {
        var menus = await repository.QueryAsync(query, userId, cancellationToken).ConfigureAwait(false);
        return SysMenuTreeBuilder.BuildTreeSelect(SysMenuTreeBuilder.BuildTree(menus));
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

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysMenu menu, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        SysMenuMutationValidator.Validate(menu, requireId: false);
        if (await repository.FindByNameAndParentAsync(menu.MenuName, menu.ParentId, cancellationToken).ConfigureAwait(false) is not null)
            throw new SysMenuConflictException($"新增菜单“{menu.MenuName}”失败，菜单名称已存在。");
        menu.CreateBy = actor;
        return await repository.InsertAsync(menu, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysMenu menu, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(menu);
        SysMenuMutationValidator.Validate(menu, requireId: true);
        if (menu.MenuId == menu.ParentId)
            throw new SysMenuHierarchyException($"修改菜单“{menu.MenuName}”失败，上级菜单不能选择自己。");

        var duplicate = await repository.FindByNameAndParentAsync(menu.MenuName, menu.ParentId, cancellationToken)
            .ConfigureAwait(false);
        if (duplicate is not null && duplicate.MenuId != menu.MenuId)
            throw new SysMenuConflictException($"修改菜单“{menu.MenuName}”失败，菜单名称已存在。");
        menu.UpdateBy = actor;
        return await repository.UpdateAsync(menu, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<SysMenuDeleteResult> DeleteAsync(long menuId, CancellationToken cancellationToken = default)
    {
        if (menuId <= 0) throw new ArgumentOutOfRangeException(nameof(menuId));
        return repository.DeleteAsync(menuId, cancellationToken);
    }
}
