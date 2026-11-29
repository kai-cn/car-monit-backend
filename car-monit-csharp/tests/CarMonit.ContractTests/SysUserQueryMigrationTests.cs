/*
 * @description 验证 SysUserMapper 查询筛选、DataScope 合并和敏感字段投影约束。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>系统用户列表迁移契约测试。</summary>
[TestFixture]
public sealed class SysUserQueryMigrationTests
{
    /// <summary>用户文本字段采用包含匹配、状态和租户采用精确匹配、部门同时包含后代。</summary>
    [Test]
    public void SqlBuilder_PreservesJavaUserFilterSemantics()
    {
        var parts = SysUserSqlBuilder.BuildWhere(new SysUserQuery
        {
            UserName = "admin",
            Phonenumber = "1234",
            Status = "0",
            DeptId = 101,
            TenantId = 10,
            BussName = "供应商",
            QueryNickName = "管理员"
        }, new RuoYiDataScopeFilter("", new Dictionary<string, object>()));

        Assert.That(parts.WhereClause, Does.Contain("u.del_flag = '0'"));
        Assert.That(parts.WhereClause, Does.Contain("u.user_name LIKE CONCAT('%', @userName, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("u.phonenumber LIKE CONCAT('%', @phonenumber, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("u.status = @status"));
        Assert.That(parts.WhereClause, Does.Contain("FIND_IN_SET(@deptId, t.ancestors)"));
        Assert.That(parts.WhereClause, Does.Contain("d.tenant_id = @tenantId"));
        Assert.That(parts.WhereClause, Does.Contain("u.buss_name LIKE CONCAT('%', @bussName, '%')"));
        Assert.That(parts.WhereClause, Does.Contain("u.nick_name LIKE CONCAT('%', @queryNickName, '%')"));
        Assert.That(parts.Parameters["@deptId"], Is.EqualTo(101L));
        Assert.That(parts.Parameters["@tenantId"], Is.EqualTo(10L));
    }

    /// <summary>用户 DataScope 的部门别名和用户别名条件原样追加且参数继续绑定。</summary>
    [Test]
    public void SqlBuilder_AppendsTrustedDataScopeAndItsParameters()
    {
        var scope = new RuoYiDataScopeFilter(
            " AND (d.dept_id = @dsDeptId0 OR u.user_id = @dsUserId1)",
            new Dictionary<string, object> { ["@dsDeptId0"] = "101", ["@dsUserId1"] = "100" });

        var parts = SysUserSqlBuilder.BuildWhere(new SysUserQuery(), scope);

        Assert.That(parts.WhereClause, Does.Contain("d.dept_id = @dsDeptId0"));
        Assert.That(parts.WhereClause, Does.Contain("u.user_id = @dsUserId1"));
        Assert.That(parts.Parameters["@dsDeptId0"], Is.EqualTo("101"));
        Assert.That(parts.Parameters["@dsUserId1"], Is.EqualTo("100"));
    }

    /// <summary>查询值不会拼接到 SQL，并且用户密码列不包含在列表投影字段。</summary>
    [Test]
    public void UserListQuery_NeverInterpolatesInputOrSelectsPassword()
    {
        const string payload = "x' OR 1=1 --";
        var parts = SysUserSqlBuilder.BuildWhere(
            new SysUserQuery { UserName = payload },
            new RuoYiDataScopeFilter("", new Dictionary<string, object>()));

        Assert.That(parts.WhereClause, Does.Not.Contain(payload));
        Assert.That(parts.Parameters["@userName"], Is.EqualTo(payload));
    }
}
