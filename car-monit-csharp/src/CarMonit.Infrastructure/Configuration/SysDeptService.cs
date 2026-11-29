/*
 * @description 迁移 Java SysDeptServiceImpl，维护部门树、机构编码、租户和删除约束。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Persistence;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>组织机构管理服务。</summary>
/// <param name="repository">MySQL sys_dept 仓储。</param>
public sealed class SysDeptService(ISysDeptRepository repository) : ISysDeptService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysDept>> QueryAsync(
        SysDeptQuery query,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, dataScope, cancellationToken);

    /// <inheritdoc/>
    public Task<SysDept?> FindByIdAsync(
        long deptId,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(deptId, dataScope, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDept>> BuildTreeAsync(
        SysDeptQuery query,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var rows = await repository.QueryAsync(query, dataScope, cancellationToken).ConfigureAwait(false);
        return SysDeptTreeBuilder.Build(rows);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDeptTreeSelect>> BuildTreeSelectAsync(
        SysDeptQuery query,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var tree = await BuildTreeAsync(query, dataScope, cancellationToken).ConfigureAwait(false);
        return SysDeptTreeBuilder.ToTreeSelect(tree);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<long> CheckedKeys, IReadOnlyList<SysDeptTreeSelect> Departments)> BuildRoleTreeAsync(
        long roleId,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var departments = await BuildTreeSelectAsync(new SysDeptQuery(), dataScope, cancellationToken)
            .ConfigureAwait(false);
        var available = FlattenTree(departments).ToHashSet();
        var checkedKeys = await repository.FindDepartmentIdsByRoleAsync(
            roleId, strict: true, cancellationToken).ConfigureAwait(false);
        return (checkedKeys.Where(available.Contains).ToArray(), departments);
    }

    /// <inheritdoc/>
    public async Task<bool> IsNameUniqueAsync(SysDept item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        var parentId = item.ParentId ?? 0L;
        var existing = await repository.FindByNameAndParentAsync(
            item.DeptName.Trim(), parentId, cancellationToken).ConfigureAwait(false);
        return existing is null || existing.DeptId == item.DeptId;
    }

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysDept item, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        Validate(item);
        var parentId = item.ParentId ?? 0L;
        if (parentId > 0 && await repository.FindByIdAsync(parentId, dataScope, cancellationToken).ConfigureAwait(false) is null)
            throw new SysDeptParentNotFoundException("上级部门不存在或不在当前数据范围内。");
        if (!await IsNameUniqueAsync(item, cancellationToken).ConfigureAwait(false))
            throw new SysDeptConflictException($"新增部门“{item.DeptName}”失败，部门名称已存在。");

        return await repository.InsertAsync(item, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(
        SysDept item,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!item.DeptId.HasValue || item.DeptId <= 0)
            throw new ArgumentException("修改部门必须提供 deptId。", nameof(item));
        Validate(item);

        var existing = await repository.FindByIdAsync(item.DeptId.Value, dataScope, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null) return false;

        item.ParentId ??= existing.ParentId ?? 0L;
        if (item.ParentId == item.DeptId)
            throw new SysDeptHierarchyException("修改部门失败，上级部门不能是自己。");
        if (item.ParentId > 0 &&
            await repository.FindByIdAsync(item.ParentId.Value, dataScope, cancellationToken).ConfigureAwait(false) is null)
            throw new SysDeptParentNotFoundException("上级部门不存在或不在当前数据范围内。");

        if (!await IsNameUniqueAsync(item, cancellationToken).ConfigureAwait(false))
            throw new SysDeptConflictException($"修改部门“{item.DeptName}”失败，部门名称已存在。");

        if (item.Status == "1" &&
            await repository.CountNormalDescendantsAsync(item.DeptId.Value, cancellationToken).ConfigureAwait(false) > 0)
            throw new SysDeptDisableConflictException("该部门包含未停用的子部门，不能停用。");

        return await repository.UpdateAsync(item, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<SysDeptDeleteResult> DeleteAsync(
        long deptId,
        RuoYiDataScopeFilter dataScope,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.FindByIdAsync(deptId, dataScope, cancellationToken).ConfigureAwait(false);
        if (existing is null) return SysDeptDeleteResult.NotFound;
        if (await repository.CountChildrenAsync(deptId, cancellationToken).ConfigureAwait(false) > 0)
            return SysDeptDeleteResult.HasChildren;
        if (await repository.CountActiveUsersAsync(deptId, cancellationToken).ConfigureAwait(false) > 0)
            return SysDeptDeleteResult.HasUsers;
        return await repository.SoftDeleteAsync(deptId, cancellationToken).ConfigureAwait(false)
            ? SysDeptDeleteResult.Deleted
            : SysDeptDeleteResult.NotFound;
    }

    private static void Validate(SysDept item)
    {
        if (string.IsNullOrWhiteSpace(item.DeptName) || item.DeptName.Length > 30)
            throw new ArgumentException("部门名称不能为空且不能超过30个字符。", nameof(item.DeptName));
        if (string.IsNullOrWhiteSpace(item.OrderNum))
            throw new ArgumentException("显示顺序不能为空。", nameof(item.OrderNum));
        if (item.OrderNum.Length > 10)
            throw new ArgumentException("显示顺序长度不能超过10个字符。", nameof(item.OrderNum));
        if (item.Phone?.Length > 11)
            throw new ArgumentException("联系电话长度不能超过11个字符。", nameof(item.Phone));
        if (item.Email?.Length > 50)
            throw new ArgumentException("邮箱长度不能超过50个字符。", nameof(item.Email));
        if (!string.IsNullOrWhiteSpace(item.Email) && !System.Net.Mail.MailAddress.TryCreate(item.Email, out _))
            throw new ArgumentException("邮箱格式不正确。", nameof(item.Email));
        if (item.Status is not ("0" or "1"))
            throw new ArgumentException("部门状态仅支持 0 正常或 1 停用。", nameof(item.Status));
        if (item.IsUint is not ("0" or "1"))
            throw new ArgumentException("单位标志 isUint 仅支持 0 或 1。", nameof(item.IsUint));
    }

    private static IEnumerable<long> FlattenTree(IEnumerable<SysDeptTreeSelect> nodes)
    {
        foreach (var node in nodes)
        {
            yield return node.Id;
            foreach (var child in FlattenTree(node.Children))
                yield return child;
        }
    }
}

/// <summary>构造 Java SysDeptServiceImpl 所需的部门树及下拉树结构。</summary>
public static class SysDeptTreeBuilder
{
    /// <summary>按 parentId 将平面部门列表构建树；缺失父节点时保留为根节点。</summary>
    /// <param name="departments">按数据权限预先收窄的部门列表。</param>
    /// <returns>树根节点；输入为空时返回空集合。</returns>
    public static IReadOnlyList<SysDept> Build(IReadOnlyList<SysDept> departments)
    {
        ArgumentNullException.ThrowIfNull(departments);
        var nodes = departments
            .Where(item => item.DeptId.HasValue)
            .ToDictionary(item => item.DeptId!.Value);
        foreach (var node in nodes.Values)
        {
            node.Children = [];
        }

        var roots = new List<SysDept>();
        foreach (var node in nodes.Values.OrderBy(item => item.ParentId).ThenBy(item => item.OrderNum, StringComparer.Ordinal))
        {
            var parentId = node.ParentId ?? 0L;
            if (parentId > 0 && parentId != node.DeptId && nodes.TryGetValue(parentId, out var parent))
            {
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        // NOTE: 旧数据如有环且没有根节点时，退回平面列表，避免递归死循环并让数据修复可见。
        return roots.Count > 0 ? roots : nodes.Values.ToArray();
    }

    /// <summary>将部门树转换成 Java TreeSelect 的 id/label/children 结构。</summary>
    /// <param name="tree">部门树。</param>
    /// <returns>给 Vue 树形下拉控件使用的节点集合。</returns>
    public static IReadOnlyList<SysDeptTreeSelect> ToTreeSelect(IEnumerable<SysDept> tree) =>
        tree.Select(item => new SysDeptTreeSelect
        {
            Id = item.DeptId ?? 0L,
            Label = item.DeptName,
            Children = ToTreeSelect(item.Children)
        }).ToArray();
}

/// <summary>同级部门名称冲突。</summary>
public sealed class SysDeptConflictException(string message) : Exception(message);

/// <summary>停用部门仍包含正常状态后代部门。</summary>
public sealed class SysDeptDisableConflictException(string message) : Exception(message);
