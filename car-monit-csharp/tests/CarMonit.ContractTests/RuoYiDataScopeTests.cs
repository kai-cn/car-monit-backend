/*
 * @description 验证 Java DataScopeAspect 的角色并集、全量权限及安全 SQL 参数行为。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Security;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>DataScopeFilter 与 Java scope 1-5 的差异契约测试。</summary>
[TestFixture]
public sealed class RuoYiDataScopeTests
{
    /// <summary>custom、dept、dept-and-child 三种角色权限用 OR 合并且值全部参数化。</summary>
    [Test]
    public void Build_CombinesRoleScopesWithSqlParameters()
    {
        RuoYiLoginRoleRecord[] roles =
        [
            new("11", "自定义", "custom", "1", "2", "0", "0"),
            new("12", "本部门", "dept", "2", "3", "0", "0"),
            new("13", "部门及下级", "children", "3", "4", "0", "0")
        ];

        var filter = RuoYiDataScopeSqlBuilder.Build(roles, "101", "201", "u", "u");

        Assert.That(filter.SqlFragment, Does.StartWith(" AND ("));
        Assert.That(filter.SqlFragment, Does.Contain("u.dept_id IN (SELECT dept_id FROM sys_role_dept"));
        Assert.That(filter.SqlFragment, Does.Contain("u.dept_id = @dsDeptId1"));
        Assert.That(filter.SqlFragment, Does.Contain("FIND_IN_SET(@dsChildDeptId2, ancestors)"));
        Assert.That(filter.Parameters["@dsRoleId0"], Is.EqualTo("11"));
        Assert.That(filter.Parameters["@dsDeptId1"], Is.EqualTo("201"));
        Assert.That(filter.Parameters["@dsChildDeptId2"], Is.EqualTo("201"));
    }

    /// <summary>任一角色的数据范围为 all 时覆盖其他角色，等价 Java 清空 OR 条件。</summary>
    [Test]
    public void Build_AllScopeClearsEarlierRestrictions()
    {
        RuoYiLoginRoleRecord[] roles =
        [
            new("11", "本人", "self", "1", "5", "0", "0"),
            new("12", "全量", "all", "2", "1", "0", "0")
        ];

        var filter = RuoYiDataScopeSqlBuilder.Build(roles, "101", "201", "u", "u");

        Assert.That(filter.SqlFragment, Is.Empty);
        Assert.That(filter.Parameters, Is.Empty);
    }

    /// <summary>self scope 无 userAlias 时显式生成 1=0，不会扩大到全部记录。</summary>
    [Test]
    public void Build_SelfScopeWithoutUserAliasDeniesAllRows()
    {
        RuoYiLoginRoleRecord[] roles = [new("11", "本人", "self", "1", "5", "0", "0")];

        var filter = RuoYiDataScopeSqlBuilder.Build(roles, "101", "201", "u", null);

        Assert.That(filter.SqlFragment, Is.EqualTo(" AND (1=0)"));
    }

    /// <summary>部门别名和用户别名均只接受可信 SQL 标识符。</summary>
    [Test]
    public void Build_RejectsInjectedAliases()
    {
        RuoYiLoginRoleRecord[] roles = [new("11", "本人", "self", "1", "5", "0", "0")];

        Assert.Throws<ArgumentException>(() =>
            RuoYiDataScopeSqlBuilder.Build(roles, "101", "201", "u; DROP TABLE sys_user", "u"));
        Assert.Throws<ArgumentException>(() =>
            RuoYiDataScopeSqlBuilder.Build(roles, "101", "201", "u", "u --"));
    }
}
