/*
 * @description 定义角色管理、菜单授权和自定义数据范围业务用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>RuoYi 角色管理服务。</summary>
public interface ISysRoleService
{
    /// <summary>分页查询角色列表，数据范围从当前用户角色集合计算。</summary>
    Task<(IReadOnlyList<SysRole> Rows, long Total)> QueryAsync(SysRoleQuery query, RuoYiDataScopeFilter dataScope,
        int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取角色详情。</summary>
    Task<SysRole?> FindByIdAsync(long roleId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取角色下拉选项。</summary>
    Task<IReadOnlyList<SysRole>> FindAllAsync(RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取当前 DataScope 内的角色导出行；调用方传入包含超限探测行的上限。</summary>
    Task<IReadOnlyList<SysRole>> QueryForExportAsync(SysRoleQuery query, RuoYiDataScopeFilter dataScope, int maxRows, CancellationToken cancellationToken = default);
    /// <summary>校验角色名称全局唯一（包括逻辑删除记录）。</summary>
    Task<bool> IsRoleNameUniqueAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>校验角色权限标识全局唯一（包括逻辑删除记录）。</summary>
    Task<bool> IsRoleKeyUniqueAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>新增角色及菜单权限。</summary>
    Task<long> CreateAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>更新角色并替换菜单授权。</summary>
    Task<bool> UpdateAsync(SysRole role, CancellationToken cancellationToken = default);
    /// <summary>保存自定义数据范围和部门关联。</summary>
    Task<bool> UpdateDataScopeAsync(SysRole role, string? updateBy, CancellationToken cancellationToken = default);
    /// <summary>更新角色启停状态。</summary>
    Task<bool> UpdateStatusAsync(SysRole role, string? updateBy, CancellationToken cancellationToken = default);
    /// <summary>批量删除角色；保护超级管理员并拒绝删除已有用户的角色。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> roleIds, CancellationToken cancellationToken = default);
    /// <summary>读取指定用户的角色主键集合，用于用户编辑表单回显。</summary>
    Task<IReadOnlyList<long>> FindRoleIdsByUserAsync(long userId, CancellationToken cancellationToken = default);
    /// <summary>检查角色是否分配给指定用户。</summary>
    Task<bool> IsAssignedToUserAsync(long roleId, long userId, CancellationToken cancellationToken = default);
}
