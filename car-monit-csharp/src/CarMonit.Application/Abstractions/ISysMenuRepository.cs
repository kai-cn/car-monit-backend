/*
 * @description 定义 sys_menu 与 sys_role_menu 菜单读取、写入及授权检查的数据访问端口。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统菜单仓储；角色授权关系的写入仍由 SysRoleRepository 维护。</summary>
public interface ISysMenuRepository
{
    /// <summary>读取管理员全量菜单或当前用户角色菜单。</summary>
    Task<IReadOnlyList<SysMenu>> QueryAsync(SysMenuQuery query, long userId, CancellationToken cancellationToken = default);
    /// <summary>按主键读取菜单详情。</summary>
    Task<SysMenu?> FindByIdAsync(long menuId, CancellationToken cancellationToken = default);
    /// <summary>按父菜单和名称精确查询同级菜单，用于唯一性检查。</summary>
    Task<SysMenu?> FindByNameAndParentAsync(string menuName, long parentId, CancellationToken cancellationToken = default);
    /// <summary>新增菜单并返回数据库主键。</summary>
    Task<long> InsertAsync(SysMenu menu, CancellationToken cancellationToken = default);
    /// <summary>更新菜单资料。</summary>
    Task<bool> UpdateAsync(SysMenu menu, CancellationToken cancellationToken = default);
    /// <summary>在事务中检查子菜单/角色关联并删除菜单。</summary>
    Task<SysMenuDeleteResult> DeleteAsync(long menuId, CancellationToken cancellationToken = default);
    /// <summary>按 Java menu_check_strictly 规则读取角色已选菜单主键。</summary>
    Task<IReadOnlyList<long>> FindMenuIdsByRoleAsync(long roleId, CancellationToken cancellationToken = default);
}
