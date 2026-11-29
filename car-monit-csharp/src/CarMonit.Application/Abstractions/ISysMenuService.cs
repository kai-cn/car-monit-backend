/*
 * @description 定义 Java SysMenuController 列表、详情和树选择菜单查询用例。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统菜单查询与树结构服务。</summary>
public interface ISysMenuService
{
    /// <summary>按当前用户角色可见范围查询菜单列表。</summary>
    /// <param name="query">菜单名称、显示和启用状态条件。</param>
    /// <param name="userId">当前已认证用户主键。</param>
    /// <param name="cancellationToken">数据库取消令牌。</param>
    /// <returns>扁平菜单列表。</returns>
    Task<IReadOnlyList<SysMenu>> QueryAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default);

    /// <summary>读取菜单详情。</summary>
    /// <param name="menuId">菜单主键。</param>
    /// <param name="cancellationToken">数据库取消令牌。</param>
    /// <returns>菜单详情；不存在时为 null。</returns>
    Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default);

    /// <summary>生成当前用户菜单下拉树。</summary>
    /// <param name="query">菜单过滤条件。</param>
    /// <param name="userId">当前已认证用户主键。</param>
    /// <param name="cancellationToken">数据库取消令牌。</param>
    /// <returns>TreeSelect 兼容的树状菜单选择项。</returns>
    Task<IReadOnlyList<SysMenuTreeSelect>> BuildTreeSelectAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default);

    /// <summary>生成角色授权菜单树和已选菜单 ID。</summary>
    /// <param name="roleId">目标角色主键。</param>
    /// <param name="userId">当前登录用户主键；决定当前可见菜单集合。</param>
    /// <param name="cancellationToken">数据库取消令牌。</param>
    /// <returns>当前用户可见菜单树及角色已选菜单 ID。</returns>
    Task<(IReadOnlyList<long> CheckedKeys, IReadOnlyList<SysMenuTreeSelect> Menus)> BuildRoleTreeAsync(
        long roleId, long userId, CancellationToken cancellationToken = default);
}
