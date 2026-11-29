/*
 * @description 定义角色表及角色菜单/部门关联表的 MySQL 持久化端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>RuoYi 角色仓储，关联关系维护由事务方法封装。</summary>
public interface ISysRoleRepository
{
    /// <summary>分页查询当前 DataScope 可见的角色列表。</summary>
    Task<(IReadOnlyList<SysRole> Rows, long Total)> QueryAsync(SysRoleQuery query, RuoYiDataScopeFilter dataScope,
        int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取当前 DataScope 可见的角色详情。</summary>
    Task<SysRole?> FindByIdAsync(long roleId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取所有当前 DataScope 可见的角色选项。</summary>
    Task<IReadOnlyList<SysRole>> FindAllAsync(RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>按筛选和 DataScope 读取导出行；maxRows 用于限制单次导出内存。</summary>
    Task<IReadOnlyList<SysRole>> QueryForExportAsync(SysRoleQuery query, RuoYiDataScopeFilter dataScope, int maxRows, CancellationToken cancellationToken = default);
    /// <summary>检查角色名称是否被任何（含逻辑删除）记录占用。</summary>
    Task<SysRole?> FindByNameAsync(string roleName, CancellationToken cancellationToken = default);
    /// <summary>检查角色权限标识是否被任何（含逻辑删除）记录占用。</summary>
    Task<SysRole?> FindByKeyAsync(string roleKey, CancellationToken cancellationToken = default);
    /// <summary>新增角色及菜单关联，在同一事务内返回新主键。</summary>
    Task<long> InsertAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>更新角色并全量替换菜单关联，在同一事务内完成。</summary>
    Task<bool> UpdateAndReplaceMenusAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>修改 data_scope/dept_check_strictly 并替换 sys_role_dept，在同一事务内完成。</summary>
    Task<bool> UpdateDataScopeAsync(long roleId, string dataScope, bool strict, IReadOnlyList<long> deptIds,
        string? updateBy, CancellationToken cancellationToken = default);
    /// <summary>修改角色启停状态。</summary>
    Task<bool> UpdateStatusAsync(long roleId, string status, string? updateBy, CancellationToken cancellationToken = default);
    /// <summary>原子删除多个角色；任一角色已分配给用户时整批回滚。</summary>
    Task<int> DeleteRolesAsync(IReadOnlyList<long> roleIds, CancellationToken cancellationToken = default);
    /// <summary>查询角色已分配用户数。</summary>
    Task<int> CountUsersAsync(long roleId, CancellationToken cancellationToken = default);
    /// <summary>读取指定用户的全部角色主键，保留 Java selectRoleListByUserId 关联语义。</summary>
    Task<IReadOnlyList<long>> FindRoleIdsByUserAsync(long userId, CancellationToken cancellationToken = default);
    /// <summary>查询指定用户是否拥有角色。</summary>
    Task<bool> ExistsUserRoleAsync(long roleId, long userId, CancellationToken cancellationToken = default);
}
