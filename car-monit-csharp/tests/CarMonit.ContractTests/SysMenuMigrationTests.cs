/*
 * @description 验证 SysMenuMapper 的菜单读写规则、参数化过滤和路由权限。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using System.Reflection;
using CarMonit.Api.Controllers;
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>系统菜单迁移契约测试。</summary>
[TestFixture]
public sealed class SysMenuMigrationTests
{
    /// <summary>管理员查询全菜单，不加入角色关联表；普通用户查询只返回其角色菜单。</summary>
    [Test]
    public void SqlBuilder_UsesJavaAdministratorAndUserBranches()
    {
        var admin = SysMenuSqlBuilder.BuildList(new SysMenuQuery(), 1);
        var user = SysMenuSqlBuilder.BuildList(new SysMenuQuery(), 12);
        Assert.That(admin.CommandText, Does.Contain("FROM sys_menu m"));
        Assert.That(admin.CommandText, Does.Not.Contain("sys_user_role"));
        Assert.That(user.CommandText, Does.Contain("LEFT JOIN sys_user_role ur"));
        Assert.That(user.CommandText, Does.Contain("WHERE ur.user_id = @userId"));
        Assert.That(user.Parameters["@userId"], Is.EqualTo(12L));
    }

    /// <summary>菜单筛选文本只作为参数绑定，状态和可见状态使用等值匹配。</summary>
    [Test]
    public void SqlBuilder_UsesContainsAndExactFiltersWithoutInterpolation()
    {
        const string payload = "菜单' OR 1=1 --";
        var parts = SysMenuSqlBuilder.BuildList(new SysMenuQuery { MenuName = payload, Visible = "0", Status = "0" }, 1);
        Assert.That(parts.CommandText, Does.Contain("m.menu_name LIKE CONCAT('%', @menuName, '%')"));
        Assert.That(parts.CommandText, Does.Contain("m.visible = @visible"));
        Assert.That(parts.CommandText, Does.Contain("m.status = @status"));
        Assert.That(parts.CommandText, Does.Not.Contain(payload));
        Assert.That(parts.Parameters["@menuName"], Is.EqualTo(payload));
    }

    /// <summary>平面菜单按 parentId 组装为根节点树。</summary>
    [Test]
    public void TreeBuilder_BuildsNestedMenuTree()
    {
        var tree = SysMenuTreeBuilder.BuildTree([
            new() { MenuId = 10, ParentId = 0, MenuName = "系统管理" },
            new() { MenuId = 11, ParentId = 10, MenuName = "菜单管理" },
            new() { MenuId = 12, ParentId = 11, MenuName = "新增菜单" }
        ]);
        Assert.That(tree, Has.Count.EqualTo(1));
        Assert.That(tree[0].Children, Has.Count.EqualTo(1));
        Assert.That(tree[0].Children[0].Children[0].MenuId, Is.EqualTo(12));
    }

    /// <summary>叶子 TreeSelect 节点省略 children 属性。</summary>
    [Test]
    public void TreeBuilder_OmitsChildrenOnLeafNode()
    {
        var tree = SysMenuTreeBuilder.BuildTreeSelect(SysMenuTreeBuilder.BuildTree([
            new() { MenuId = 2, ParentId = 0, MenuName = "菜单" }
        ]));
        Assert.That(tree[0].Id, Is.EqualTo(2));
        Assert.That(tree[0].Children, Is.Null);
    }

    /// <summary>外链菜单必须使用 HTTP(S) 地址。</summary>
    [Test]
    public void MutationValidator_EnforcesExternalLinkScheme()
    {
        Assert.DoesNotThrow(() => SysMenuMutationValidator.Validate(new()
        {
            MenuName = "外部帮助", OrderNum = "1", MenuType = "C", IsFrame = "0", Path = "https://example.test"
        }, false));
        Assert.Throws<ArgumentException>(() => SysMenuMutationValidator.Validate(new()
        {
            MenuName = "错误外链", OrderNum = "1", MenuType = "C", IsFrame = "0", Path = "/docs"
        }, false));
    }

    /// <summary>修改菜单不能把自身设为父节点，名称长度与 Java 注解一致。</summary>
    [Test]
    public void MutationValidator_RejectsInvalidParentIdAndLongName()
    {
        Assert.Throws<ArgumentException>(() => SysMenuMutationValidator.Validate(new()
        {
            MenuId = 8, ParentId = 8, MenuName = "菜单", OrderNum = "1", MenuType = "M"
        }, true));
        Assert.Throws<ArgumentException>(() => SysMenuMutationValidator.Validate(new()
        {
            MenuName = new string('a', 51), OrderNum = "1", MenuType = "M"
        }, false));
    }

    /// <summary>菜单管理写入接口使用 Java system:menu:* 权限。</summary>
    [TestCase(nameof(SysMenuController.Add), "perm:system:menu:add")]
    [TestCase(nameof(SysMenuController.Edit), "perm:system:menu:edit")]
    [TestCase(nameof(SysMenuController.Remove), "perm:system:menu:remove")]
    public void MutationEndpoints_RequireJavaPermissions(string methodName, string expectedPolicy)
    {
        var method = typeof(SysMenuController).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        Assert.That(method?.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(expectedPolicy));
    }

    /// <summary>菜单列表必须持有 Java system:menu:list 权限。</summary>
    [Test]
    public void MenuList_RequiresJavaListPermission()
    {
        var method = typeof(SysMenuController).GetMethod(nameof(SysMenuController.List), BindingFlags.Instance | BindingFlags.Public);
        Assert.That(method?.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo("perm:system:menu:list"));
    }
}
