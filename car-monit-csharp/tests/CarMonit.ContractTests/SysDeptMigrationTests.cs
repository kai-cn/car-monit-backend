/*
 * @description 验证部门树结构、角色数据范围 SQL 与 Java sub_code 编码兼容性。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Security;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>SysDept 组织树和数据权限契约测试。</summary>
[TestFixture]
public sealed class SysDeptMigrationTests
{
    /// <summary>缺失父节点时将部门保留为根节点，正常父子关系必须嵌套。</summary>
    [Test]
    public void DepartmentTree_BuildsChildrenAndPreservesOrphans()
    {
        var rows = new[]
        {
            new SysDept { DeptId = 1, ParentId = 0, DeptName = "总公司", OrderNum = "1" },
            new SysDept { DeptId = 2, ParentId = 1, DeptName = "一分公司", OrderNum = "1" },
            new SysDept { DeptId = 3, ParentId = 99, DeptName = "待修复历史部门", OrderNum = "2" }
        };

        var tree = SysDeptTreeBuilder.Build(rows);

        Assert.That(tree, Has.Count.EqualTo(2));
        var root = tree.Single(item => item.DeptId == 1);
        Assert.That(root.Children, Has.Count.EqualTo(1));
        Assert.That(root.Children[0].DeptId, Is.EqualTo(2));
        Assert.That(tree.Any(item => item.DeptId == 3), Is.True);

        var select = SysDeptTreeBuilder.ToTreeSelect(tree);
        Assert.That(select.Single(item => item.Id == 1).Children.Single().Label, Is.EqualTo("一分公司"));
    }

    /// <summary>部门过滤值必须参数化，DataScope=4 必须将当前部门后代条件加入 SQL。</summary>
    [Test]
    public void DepartmentSqlBuilder_CombinesFiltersWithParameterizedDataScope()
    {
        var role = new RuoYiLoginRoleRecord("20", "部门管理员", "deptAdmin", "2", "4", "0", "0");
        var scope = RuoYiDataScopeSqlBuilder.Build(
            [role], userId: "100", departmentId: "101", departmentAlias: "d", userAlias: null);

        var parts = SysDeptSqlBuilder.Build(
            new SysDeptQuery { DeptName = "O'Reilly", ParentId = 101 },
            scope);

        Assert.Multiple(() =>
        {
            Assert.That(parts.WhereClause, Does.Contain("d.del_flag = '0'"));
            Assert.That(parts.WhereClause, Does.Contain("d.dept_name LIKE CONCAT('%', @deptName, '%')"));
            Assert.That(parts.WhereClause, Does.Contain("d.parent_id = @parentId"));
            Assert.That(parts.WhereClause, Does.Contain("d.dept_id IN (SELECT dept_id FROM sys_dept"));
            Assert.That(parts.WhereClause, Does.Not.Contain("AND AND"));
            Assert.That(parts.WhereClause, Does.Not.Contain("O'Reilly"));
            Assert.That(parts.Parameters["@deptName"], Is.EqualTo("O'Reilly"));
            Assert.That(parts.Parameters["@parentId"], Is.EqualTo(101L));
            Assert.That(parts.Parameters["@dsChildDeptId0"], Is.EqualTo("101"));
        });
    }

    /// <summary>任何角色具有全量数据范围时不再拼接部门过滤条件。</summary>
    [Test]
    public void DepartmentSqlBuilder_FullScopeRoleOverridesRestrictedRole()
    {
        var roles = new[]
        {
            new RuoYiLoginRoleRecord("20", "部门管理员", "deptAdmin", "2", "4", "0", "0"),
            new RuoYiLoginRoleRecord("1", "管理员", "admin", "1", "1", "0", "0")
        };
        var scope = RuoYiDataScopeSqlBuilder.Build(
            roles, "100", "101", "d", null);

        Assert.That(scope.SqlFragment, Is.Empty);
        Assert.That(scope.Parameters, Is.Empty);
    }

    /// <summary>根单位编码和部门子编码序号与 Java legacy 的字符串拼接规则一致。</summary>
    [TestCase(1, "001")]
    [TestCase(9, "009")]
    [TestCase(10, "0010")]
    [TestCase(100, "00100")]
    public void DepartmentSubCodeBuilder_RootUsesJavaPrefix(int sequence, string expected)
    {
        Assert.That(SysDeptSubCodeBuilder.Build(null, true, sequence), Is.EqualTo(expected));
    }

    /// <summary>非根部门编码按一位、两位和三位序号保留 Java 的补零规则。</summary>
    [TestCase(1, "001")]
    [TestCase(9, "009")]
    [TestCase(10, "010")]
    [TestCase(99, "099")]
    [TestCase(100, "100")]
    public void DepartmentSubCodeBuilder_ChildUsesJavaSuffix(int sequence, string expected)
    {
        Assert.That(SysDeptSubCodeBuilder.Build("001-001", false, sequence), Is.EqualTo("001-001-" + expected));
    }
}
