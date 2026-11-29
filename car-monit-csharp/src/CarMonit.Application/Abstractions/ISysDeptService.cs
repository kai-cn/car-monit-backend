/*
 * @description 定义部门树、部门维护、角色部门树和删除保护业务用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>组织机构业务服务。</summary>
public interface ISysDeptService
{
    /// <summary>查询指定数据权限内的部门集合。</summary>
    Task<IReadOnlyList<SysDept>> QueryAsync(SysDeptQuery query, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取指定权限范围内的部门详情。</summary>
    Task<SysDept?> FindByIdAsync(long deptId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>构建部门树形列表。</summary>
    Task<IReadOnlyList<SysDept>> BuildTreeAsync(SysDeptQuery query, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>构建部门下拉树。</summary>
    Task<IReadOnlyList<SysDeptTreeSelect>> BuildTreeSelectAsync(SysDeptQuery query, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取角色绑定部门与部门选择树。</summary>
    Task<(IReadOnlyList<long> CheckedKeys, IReadOnlyList<SysDeptTreeSelect> Departments)> BuildRoleTreeAsync(long roleId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>检查部门名称在同一父部门下是否唯一。</summary>
    Task<bool> IsNameUniqueAsync(SysDept item, CancellationToken cancellationToken = default);
    /// <summary>在用户数据权限范围内新增部门，返回自增主键。</summary>
    /// <param name="item">新增部门数据。</param>
    /// <param name="dataScope">当前用户部门数据范围；用于验证父部门可见性。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>新部门自增主键。</returns>
    Task<long> CreateAsync(SysDept item, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>在用户数据权限范围内修改部门，并验证新旧父部门均可见。</summary>
    /// <param name="item">修改部门数据，必须包含 deptId。</param>
    /// <param name="dataScope">当前用户部门数据范围；用于验证部门和目标父部门可见性。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>更新成功时 true；记录不存在或不在数据范围时 false。</returns>
    Task<bool> UpdateAsync(SysDept item, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>删除部门；先检查子部门和用户，再写逻辑删除标记。</summary>
    Task<SysDeptDeleteResult> DeleteAsync(long deptId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
}

/// <summary>部门删除的业务结果。</summary>
public enum SysDeptDeleteResult
{
    /// <summary>部门已逻辑删除。</summary>
    Deleted,
    /// <summary>部门不存在或不在当前数据范围。</summary>
    NotFound,
    /// <summary>部门还有直接子部门。</summary>
    HasChildren,
    /// <summary>部门还有未删除用户。</summary>
    HasUsers
}
