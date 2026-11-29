/*
 * @description 定义 MySQL sys_dept 与 sys_role_dept 的参数化数据访问端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>组织机构数据仓储。</summary>
public interface ISysDeptRepository
{
    /// <summary>按筛选条件和登录用户数据范围读取部门列表。</summary>
    /// <param name="query">部门查询条件。</param>
    /// <param name="dataScope">经认证角色计算的参数化数据范围。</param>
    /// <param name="cancellationToken">查询取消令牌。</param>
    /// <returns>按父节点及显示顺序排列的部门列表。</returns>
    Task<IReadOnlyList<SysDept>> QueryAsync(SysDeptQuery query, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>在当前数据范围内读取部门详情。</summary>
    Task<SysDept?> FindByIdAsync(long deptId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>读取角色绑定的部门 ID，严格模式会去掉已勾选父节点。</summary>
    Task<IReadOnlyList<long>> FindDepartmentIdsByRoleAsync(long roleId, bool strict, CancellationToken cancellationToken = default);
    /// <summary>检查同级部门名称是否已存在。</summary>
    Task<SysDept?> FindByNameAndParentAsync(string name, long parentId, CancellationToken cancellationToken = default);
    /// <summary>统计指定部门直接子部门数量。</summary>
    Task<int> CountChildrenAsync(long deptId, CancellationToken cancellationToken = default);
    /// <summary>统计指定部门所有正常状态的后代部门数量。</summary>
    Task<int> CountNormalDescendantsAsync(long deptId, CancellationToken cancellationToken = default);
    /// <summary>统计仍属于该部门的有效用户数量。</summary>
    Task<int> CountActiveUsersAsync(long deptId, CancellationToken cancellationToken = default);
    /// <summary>在事务内创建部门并生成机构编码、树层级和租户归属。</summary>
    Task<long> InsertAsync(SysDept item, CancellationToken cancellationToken = default);
    /// <summary>在事务内修改部门，并同步子树编码、祖级路径和租户归属。</summary>
    Task<bool> UpdateAsync(SysDept item, CancellationToken cancellationToken = default);
    /// <summary>将部门逻辑删除标记更新为 Java 约定的 2。</summary>
    Task<bool> SoftDeleteAsync(long deptId, CancellationToken cancellationToken = default);
}
