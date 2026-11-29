/*
 * @description 验证 SysIndexMenuMapper 候选菜单授权、已收藏排除和用户路由边界。
 * @author GPT-6
 * @date 2026-11-29 23:25:00
 */
using System.Reflection;
using CarMonit.Api.Controllers;
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>用户常用菜单迁移契约测试。</summary>
[TestFixture]
public sealed class SysIndexMenuMigrationTests
{
    /// <summary>普通用户候选菜单必须检查角色授权、当前用户已收藏排除、可见性及叶子菜单。</summary>
    [Test]
    public void SqlBuilder_EnforcesRoleAccessVisibilityLeafAndUnpinnedRules()
    {
        var parts = SysIndexMenuSqlBuilder.BuildCandidates(new SysIndexMenuQuery(), userId: 100);

        Assert.That(parts.FromWhere, Does.Contain("t1.menu_type='C'"));
        Assert.That(parts.FromWhere, Does.Contain("t1.visible='0'"));
        Assert.That(parts.FromWhere, Does.Contain("NOT EXISTS"));
        Assert.That(parts.FromWhere, Does.Contain("FROM sys_index_menu tim"));
        Assert.That(parts.FromWhere, Does.Contain("AND tim.user_id=@userId"));
        Assert.That(parts.FromWhere, Does.Contain("FROM sys_role_menu rm"));
        Assert.That(parts.FromWhere, Does.Contain("ur.user_id=@userId"));
        Assert.That(parts.Parameters["@userId"], Is.EqualTo(100L));
    }

    /// <summary>Java 管理员分支不要求 sys_role_menu 关系，但仍排除已收藏和不可见/非叶子菜单。</summary>
    [Test]
    public void SqlBuilder_AdminBranchSkipsRoleJoin()
    {
        var parts = SysIndexMenuSqlBuilder.BuildCandidates(new SysIndexMenuQuery(), userId: 1);

        Assert.That(parts.FromWhere, Does.Not.Contain("FROM sys_role_menu rm"));
        Assert.That(parts.FromWhere, Does.Contain("t1.visible='0'"));
        Assert.That(parts.FromWhere, Does.Contain("FROM sys_index_menu tim"));
        Assert.That(parts.Parameters["@userId"], Is.EqualTo(1L));
    }

    /// <summary>菜单名称筛选使用参数化包含查找，不拼接用户输入。</summary>
    [Test]
    public void SqlBuilder_UsesParameterizedContainsFilters()
    {
        const string payload = "菜单' OR 1=1 --";
        var parts = SysIndexMenuSqlBuilder.BuildCandidates(
            new SysIndexMenuQuery { MenuName = payload, MenuName2 = "系统" }, 100);

        Assert.That(parts.FromWhere, Does.Contain("t1.menu_name LIKE CONCAT('%', @menuName, '%')"));
        Assert.That(parts.FromWhere, Does.Contain("t2.menu_name LIKE CONCAT('%', @menuName2, '%')"));
        Assert.That(parts.FromWhere, Does.Not.Contain(payload));
        Assert.That(parts.Parameters["@menuName"], Is.EqualTo(payload));
        Assert.That(parts.Parameters["@menuName2"], Is.EqualTo("系统"));
    }

    /// <summary>收藏维护路由必须有认证上下文，导出/详情/编辑权限保持 Java permission key。</summary>
    [Test]
    public void Controller_RequiresAuthenticationAndJavaPermissions()
    {
        var type = typeof(SysIndexMenuController);
        Assert.That(type.GetCustomAttribute<AuthorizeAttribute>(), Is.Not.Null);
        AssertPolicy(nameof(SysIndexMenuController.Export), "perm:system:indexmenu:export");
        AssertPolicy(nameof(SysIndexMenuController.GetInfo), "perm:system:indexmenu:query");
        AssertPolicy(nameof(SysIndexMenuController.Edit), "perm:system:indexmenu:edit");
        Assert.That(type.GetMethod(nameof(SysIndexMenuController.Add))!
            .GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.Null);
        Assert.That(type.GetMethod(nameof(SysIndexMenuController.Remove))!
            .GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.Null);
    }

    private static void AssertPolicy(string methodName, string expected)
    {
        var method = typeof(SysIndexMenuController).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        Assert.That(method?.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(expected));
    }
}
