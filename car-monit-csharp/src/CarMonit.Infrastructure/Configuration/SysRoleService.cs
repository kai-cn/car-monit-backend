/*
 * @description 实现 Java SysRoleServiceImpl 的唯一性、授权事务和超级管理员/已分配角色保护规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统角色管理服务。</summary>
/// <param name="repository">MySQL sys_role 与关联表仓储。</param>
public sealed class SysRoleService(ISysRoleRepository repository) : ISysRoleService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysRole> Rows, long Total)> QueryAsync(
        SysRoleQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
        CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, dataScope, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<SysRole?> FindByIdAsync(
        long roleId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(roleId, dataScope, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysRole>> FindAllAsync(
        RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default) =>
        repository.FindAllAsync(dataScope, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysRole>> QueryForExportAsync(
        SysRoleQuery query, RuoYiDataScopeFilter dataScope, int maxRows,
        CancellationToken cancellationToken = default) =>
        repository.QueryForExportAsync(query, dataScope, Math.Clamp(maxRows, 1, 10_001), cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> IsRoleNameUniqueAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        var existing = await repository.FindByNameAsync(role.RoleName.Trim(), cancellationToken).ConfigureAwait(false);
        return existing is null || existing.RoleId == role.RoleId;
    }

    /// <inheritdoc/>
    public async Task<bool> IsRoleKeyUniqueAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        var existing = await repository.FindByKeyAsync(role.RoleKey.Trim(), cancellationToken).ConfigureAwait(false);
        return existing is null || existing.RoleId == role.RoleId;
    }

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        Validate(role, requireId: false);
        if (!await IsRoleNameUniqueAsync(role, cancellationToken).ConfigureAwait(false))
            throw new SysRoleConflictException($"新增角色“{role.RoleName}”失败，角色名称已存在。");
        if (!await IsRoleKeyUniqueAsync(role, cancellationToken).ConfigureAwait(false))
            throw new SysRoleConflictException($"新增角色“{role.RoleName}”失败，角色权限标识已存在。");
        return await repository.InsertAsync(role, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysRole role, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        Validate(role, requireId: true);
        EnsureMutable(role.RoleId!.Value);
        if (!await IsRoleNameUniqueAsync(role, cancellationToken).ConfigureAwait(false))
            throw new SysRoleConflictException($"修改角色“{role.RoleName}”失败，角色名称已存在。");
        if (!await IsRoleKeyUniqueAsync(role, cancellationToken).ConfigureAwait(false))
            throw new SysRoleConflictException($"修改角色“{role.RoleName}”失败，角色权限标识已存在。");
        return await repository.UpdateAndReplaceMenusAsync(role, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateDataScopeAsync(
        SysRole role, string? updateBy, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        if (!role.RoleId.HasValue || role.RoleId <= 0)
            throw new ArgumentException("修改数据权限必须提供 roleId。", nameof(role));
        EnsureMutable(role.RoleId.Value);
        if (role.DataScope is not ("1" or "2" or "3" or "4" or "5"))
            throw new ArgumentException("dataScope 仅支持 1–5。", nameof(role));
        return await repository.UpdateDataScopeAsync(
            role.RoleId.Value, role.DataScope, role.DeptCheckStrictly,
            role.DeptIds.Where(id => id > 0).Distinct().ToArray(), updateBy, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateStatusAsync(
        SysRole role, string? updateBy, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);
        if (!role.RoleId.HasValue || role.RoleId <= 0)
            throw new ArgumentException("修改角色状态必须提供 roleId。", nameof(role));
        EnsureMutable(role.RoleId.Value);
        if (role.Status is not ("0" or "1"))
            throw new ArgumentException("角色状态只允许 0 或 1。", nameof(role));
        return await repository.UpdateStatusAsync(role.RoleId.Value, role.Status, updateBy, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> roleIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(roleIds);
        var ids = roleIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;
        foreach (var id in ids) EnsureMutable(id);
        return await repository.DeleteRolesAsync(ids, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<long>> FindRoleIdsByUserAsync(
        long userId, CancellationToken cancellationToken = default) =>
        repository.FindRoleIdsByUserAsync(userId, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> IsAssignedToUserAsync(
        long roleId, long userId, CancellationToken cancellationToken = default) =>
        repository.ExistsUserRoleAsync(roleId, userId, cancellationToken);

    private static void EnsureMutable(long roleId)
    {
        if (roleId == 1)
            throw new SysRoleForbiddenException("不允许操作超级管理员角色。");
    }

    private static void Validate(SysRole role, bool requireId)
    {
        if (requireId && (!role.RoleId.HasValue || role.RoleId <= 0))
            throw new ArgumentException("修改角色必须提供 roleId。", nameof(role));
        if (string.IsNullOrWhiteSpace(role.RoleName) || role.RoleName.Length > 30)
            throw new ArgumentException("角色名称不能为空且不能超过30个字符。", nameof(role));
        if (string.IsNullOrWhiteSpace(role.RoleKey) || role.RoleKey.Length > 100)
            throw new ArgumentException("角色权限标识不能为空且不能超过100个字符。", nameof(role));
        if (string.IsNullOrWhiteSpace(role.RoleSort) || role.RoleSort.Length > 10)
            throw new ArgumentException("角色排序不能为空且不能超过10个字符。", nameof(role));
        if (role.DataScope is not ("1" or "2" or "3" or "4" or "5"))
            throw new ArgumentException("dataScope 仅支持 1–5。", nameof(role));
        if (role.Status is not ("0" or "1"))
            throw new ArgumentException("角色状态只允许 0 或 1。", nameof(role));
        if (role.MenuIds.Any(id => id <= 0) || role.DeptIds.Any(id => id <= 0))
            throw new ArgumentException("菜单和部门授权列表只能包含正数主键。", nameof(role));
    }
}

/// <summary>角色名称或权限标识冲突。</summary>
/// <param name="message">可展示给管理端的冲突信息。</param>
public sealed class SysRoleConflictException(string message) : Exception(message);

/// <summary>试图新增、修改、停用或删除超级管理员角色。</summary>
/// <param name="message">拒绝原因。</param>
public sealed class SysRoleForbiddenException(string message) : Exception(message);

/// <summary>角色仍关联用户，不允许删除。</summary>
/// <param name="message">拒绝原因。</param>
public sealed class SysRoleInUseException(string message) : Exception(message);
