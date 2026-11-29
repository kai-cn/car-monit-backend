/*
 * @description 验证 SysRole 列表 DataScope、超级管理员保护、菜单授权输入与用户关联删除规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using System.Reflection;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>角色管理及数据范围迁移契约测试。</summary>
[TestFixture]
public sealed class SysRoleMigrationTests
{
    /// <summary>角色查询必须参数化角色名称，且把部门 DataScope 作为额外限制条件。</summary>
    [Test]
    public void RoleSqlBuilder_CombinesFiltersWithParameterizedDepartmentScope()
    {
        var role = new RuoYiLoginRoleRecord("20", "部门管理员", "deptAdmin", "2", "4", "0", "0");
        var scope = RuoYiDataScopeSqlBuilder.Build([role], "100", "101", "d", null);
        var query = new SysRoleQuery
        {
            RoleName = "O'Reilly",
            RoleKey = "deptAdmin",
            Status = "0",
            BeginTime = new DateTime(2026, 1, 1)
        };

        var parts = SysRoleSqlBuilder.Build(query, scope);

        Assert.Multiple(() =>
        {
            Assert.That(parts.WhereClause, Does.Contain("r.del_flag = '0'"));
            Assert.That(parts.WhereClause, Does.Contain("r.role_name LIKE CONCAT('%', @roleName, '%')"));
            Assert.That(parts.WhereClause, Does.Contain("r.role_key = @roleKey"));
            Assert.That(parts.WhereClause, Does.Contain("d.dept_id IN (SELECT dept_id FROM sys_dept"));
            Assert.That(parts.WhereClause, Does.Not.Contain("O'Reilly"));
            Assert.That(parts.WhereClause, Does.Not.Contain("AND AND"));
            Assert.That(parts.Parameters["@roleName"], Is.EqualTo("O'Reilly"));
            Assert.That(parts.Parameters["@roleKey"], Is.EqualTo("deptAdmin"));
            Assert.That(parts.Parameters["@dsChildDeptId0"], Is.EqualTo("101"));
        });
    }

    /// <summary>任何角色具有 dataScope=1 时，角色列表不应继续残留其他受限角色 SQL。</summary>
    [Test]
    public void RoleSqlBuilder_FullScopeRoleClearsRestrictedDepartmentFilter()
    {
        var roles = new[]
        {
            new RuoYiLoginRoleRecord("20", "部门管理员", "deptAdmin", "2", "4", "0", "0"),
            new RuoYiLoginRoleRecord("1", "超级管理员", "admin", "1", "1", "0", "0")
        };
        var scope = RuoYiDataScopeSqlBuilder.Build(roles, "100", "101", "d", null);
        var parts = SysRoleSqlBuilder.Build(new SysRoleQuery(), scope);

        Assert.That(parts.WhereClause, Does.Not.Contain("sys_dept"));
        Assert.That(parts.Parameters, Is.Empty);
    }

    /// <summary>roleId=1 不允许编辑基本资料、变更 DataScope、切换状态或删除。</summary>
    [Test]
    public void RoleService_ProtectsSuperAdministratorAcrossMutationOperations()
    {
        var repository = new FakeSysRoleRepository();
        var service = new SysRoleService(repository);

        Assert.ThrowsAsync<SysRoleForbiddenException>(() => service.UpdateAsync(new SysRole
        {
            RoleId = 1, RoleName = "管理员", RoleKey = "admin", RoleSort = "1"
        }));
        Assert.ThrowsAsync<SysRoleForbiddenException>(() => service.UpdateDataScopeAsync(new SysRole
        {
            RoleId = 1, DataScope = "1"
        }, "admin"));
        Assert.ThrowsAsync<SysRoleForbiddenException>(() => service.UpdateStatusAsync(new SysRole
        {
            RoleId = 1, Status = "1"
        }, "admin"));
        Assert.ThrowsAsync<SysRoleForbiddenException>(() => service.DeleteAsync([1]));
        Assert.That(repository.DeleteCalls, Is.EqualTo(0));
    }

    /// <summary>角色 DataScope 只能保存 Java 定义的 1 至 5 范围代码。</summary>
    [Test]
    public void RoleService_RejectsUnsupportedDataScopeValues()
    {
        var service = new SysRoleService(new FakeSysRoleRepository());

        Assert.ThrowsAsync<ArgumentException>(() => service.UpdateDataScopeAsync(new SysRole
        {
            RoleId = 20, DataScope = "6"
        }, "admin"));
    }

    /// <summary>保存自定义数据权限时必须调用仓储同步替换部门关系并透传 strict 标志。</summary>
    [Test]
    public async Task RoleService_PersistsCustomDepartmentScopeAndStrictFlag()
    {
        var repository = new FakeSysRoleRepository();
        var service = new SysRoleService(repository);
        var changed = await service.UpdateDataScopeAsync(new SysRole
        {
            RoleId = 20,
            DataScope = "2",
            DeptCheckStrictly = true,
            DeptIds = [101, 102, 102]
        }, "admin");

        Assert.That(changed, Is.True);
        Assert.That(repository.LastDataScope, Is.EqualTo("2"));
        Assert.That(repository.LastStrict, Is.True);
        Assert.That(repository.LastDeptIds, Is.EqualTo(new long[] { 101, 102 }));
        Assert.That(repository.LastUpdatedBy, Is.EqualTo("admin"));
    }

    /// <summary>角色一旦分配用户，仓储必须拒绝删除，服务不能吞掉该冲突。</summary>
    [Test]
    public void RoleService_RejectsDeletionWhenRoleHasAssignedUsers()
    {
        var repository = new FakeSysRoleRepository { AssignedRoleIds = [20] };
        var service = new SysRoleService(repository);

        Assert.ThrowsAsync<SysRoleInUseException>(() => service.DeleteAsync([20]));
    }

    /// <summary>新角色名称和权限字符都必须在全局范围唯一。</summary>
    [Test]
    public async Task RoleService_RejectsDuplicateRoleNameAndKey()
    {
        var repository = new FakeSysRoleRepository
        {
            ExistingName = new SysRole { RoleId = 10, RoleName = "运营员", RoleKey = "ops" },
            ExistingKey = new SysRole { RoleId = 11, RoleName = "审计员", RoleKey = "audit" }
        };
        var service = new SysRoleService(repository);

        await Assert.ThrowsAsync<SysRoleConflictException>(() => service.CreateAsync(new SysRole
        {
            RoleName = "运营员", RoleKey = "ops-new", RoleSort = "1"
        }));
        await Assert.ThrowsAsync<SysRoleConflictException>(() => service.CreateAsync(new SysRole
        {
            RoleName = "新增角色", RoleKey = "audit", RoleSort = "2"
        }));
    }

    /// <summary>角色分页列表必须具备与 Java 相同的 system:role:list 权限。</summary>
    [Test]
    public void RoleList_RequiresJavaListPermission()
    {
        var method = typeof(SysRoleController).GetMethod(nameof(SysRoleController.List),
            BindingFlags.Instance | BindingFlags.Public);
        var authorize = method?.GetCustomAttribute<AuthorizeAttribute>();

        Assert.That(authorize?.Policy, Is.EqualTo("perm:system:role:list"));
    }

    private sealed class FakeSysRoleRepository : CarMonit.Application.Abstractions.ISysRoleRepository
    {
        public SysRole? ExistingName { get; init; }
        public SysRole? ExistingKey { get; init; }
        public IReadOnlyList<long> AssignedRoleIds { get; init; } = [];
        public int DeleteCalls { get; private set; }
        public string? LastDataScope { get; private set; }
        public bool LastStrict { get; private set; }
        public IReadOnlyList<long> LastDeptIds { get; private set; } = [];
        public string? LastUpdatedBy { get; private set; }

        public Task<(IReadOnlyList<SysRole> Rows, long Total)> QueryAsync(
            SysRoleQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<SysRole>, long)>(([], 0));

        public Task<SysRole?> FindByIdAsync(
            long roleId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default) =>
            Task.FromResult<SysRole?>(null);

        public Task<IReadOnlyList<SysRole>> FindAllAsync(
            RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysRole>>([]);

        public Task<IReadOnlyList<SysRole>> QueryForExportAsync(
            SysRoleQuery query, RuoYiDataScopeFilter dataScope, int maxRows,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysRole>>([]);

        public Task<SysRole?> FindByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingName?.RoleName == roleName ? ExistingName : null);

        public Task<SysRole?> FindByKeyAsync(string roleKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(ExistingKey?.RoleKey == roleKey ? ExistingKey : null);

        public Task<long> InsertAsync(SysRole role, CancellationToken cancellationToken = default) =>
            Task.FromResult(99L);

        public Task<bool> UpdateAndReplaceMenusAsync(SysRole role, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> UpdateDataScopeAsync(
            long roleId, string dataScope, bool strict, IReadOnlyList<long> deptIds,
            string? updateBy, CancellationToken cancellationToken = default)
        {
            LastDataScope = dataScope;
            LastStrict = strict;
            LastDeptIds = deptIds;
            LastUpdatedBy = updateBy;
            return Task.FromResult(true);
        }

        public Task<bool> UpdateStatusAsync(
            long roleId, string status, string? updateBy, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<int> DeleteRolesAsync(IReadOnlyList<long> roleIds, CancellationToken cancellationToken = default)
        {
            DeleteCalls++;
            if (roleIds.Any(AssignedRoleIds.Contains))
                throw new SysRoleInUseException("角色仍关联用户。");
            return Task.FromResult(roleIds.Count);
        }

        public Task<int> CountUsersAsync(long roleId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AssignedRoleIds.Contains(roleId) ? 1 : 0);

        public Task<IReadOnlyList<long>> FindRoleIdsByUserAsync(
            long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<long>>([]);

        public Task<bool> ExistsUserRoleAsync(
            long roleId, long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(AssignedRoleIds.Contains(roleId));
    }
}
