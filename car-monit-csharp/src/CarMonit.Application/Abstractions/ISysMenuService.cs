/*
 * @description 定义 Java SysMenuController 的菜单查询、树选择和维护用例。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统菜单查询与维护业务服务。</summary>
public interface ISysMenuService
{
    /// <summary>按当前用户角色可见范围查询菜单列表。</summary>
    Task<IReadOnlyList<SysMenu>> QueryAsync(SysMenuQuery query, long userId, CancellationToken cancellationToken = default);
    /// <summary>读取菜单详情。</summary>
    Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default);
    /// <summary>生成当前用户菜单下拉树。</summary>
    Task<IReadOnlyList<SysMenuTreeSelect>> BuildTreeSelectAsync(SysMenuQuery query, long userId, CancellationToken cancellationToken = default);
    /// <summary>生成角色授权菜单树和已选菜单 ID。</summary>
    Task<(IReadOnlyList<long> CheckedKeys, IReadOnlyList<SysMenuTreeSelect> Menus)> BuildRoleTreeAsync(long roleId, long userId, CancellationToken cancellationToken = default);
    /// <summary>新增菜单并检查同级名称唯一性及外链地址规则。</summary>
    Task<long> CreateAsync(SysMenu menu, string? actor, CancellationToken cancellationToken = default);
    /// <summary>更新菜单并检查同级名称唯一性、外链地址及父节点自引用。</summary>
    Task<bool> UpdateAsync(SysMenu menu, string? actor, CancellationToken cancellationToken = default);
    /// <summary>删除菜单；存在子菜单或角色引用时返回相应拒绝结果。</summary>
    Task<SysMenuDeleteResult> DeleteAsync(long menuId, CancellationToken cancellationToken = default);
}

/// <summary>菜单删除的业务结果。</summary>
public enum SysMenuDeleteResult
{
    /// <summary>菜单已删除。</summary>
    Deleted,
    /// <summary>菜单不存在。</summary>
    NotFound,
    /// <summary>菜单存在子菜单。</summary>
    HasChildren,
    /// <summary>菜单已分配给角色。</summary>
    AssignedToRole
}
