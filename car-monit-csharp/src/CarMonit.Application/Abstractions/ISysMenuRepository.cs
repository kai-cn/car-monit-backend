/*
 * @description 定义 sys_menu 与 sys_role_menu 菜单读取及授权检查的数据访问端口。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统菜单读取仓储；角色授权关系只读，不替代 SysRoleRepository 的事务写入。</summary>
public interface ISysMenuRepository
{
    /// <summary>按 Java 菜单查询规则读取管理员全量菜单或当前用户角色菜单。</summary>
    /// <param name="query">菜单名称、显示和启用状态筛选条件。</param>
    /// <param name="userId">当前已认证登录用户主键；1 表示系统管理员。</param>
    /// <param name="cancellationToken">MySQL 查询取消令牌。</param>
    /// <returns>按 parent_id、order_num 排序的菜单平面列表。</returns>
    Task<IReadOnlyList<SysMenu>> QueryAsync(
        SysMenuQuery query, long userId, CancellationToken cancellationToken = default);

    /// <summary>按主键读取菜单详情。</summary>
    /// <param name="menuId">菜单主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消令牌。</param>
    /// <returns>菜单记录；不存在时为 null。</returns>
    Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default);

    /// <summary>按 Java menu_check_strictly 规则读取角色已选菜单主键。</summary>
    /// <param name="roleId">角色主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消令牌。</param>
    /// <returns>按 parent_id、order_num 排序的菜单 ID。</returns>
    Task<IReadOnlyList<long>> FindMenuIdsByRoleAsync(long roleId, CancellationToken cancellationToken = default);
}
