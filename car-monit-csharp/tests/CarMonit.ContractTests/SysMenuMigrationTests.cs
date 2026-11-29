/*
 * @description 验证 SysMenuMapper 的用户/管理员查询分支、参数化过滤和菜单树结构。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Api.Controllers;
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;
using System.Reflection;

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
        var parts = SysMenuSqlBuilder.BuildList(new SysMenuQuery
        {
            MenuName = payload, Visible = "0", Status = "0"
        }, 1);

        Assert.That(parts.CommandText, Does.Contain("m.menu_name LIKE CONCAT('%', @menuName, '%')"));
        Assert.That(parts.CommandText, Does.Contain("m.visible = @visible"));
        Assert.That(parts.CommandText, Does.Contain("m.status = @status"));
        Assert.That(parts.CommandText, Does.Not.Contain(payload));
        Assert.That(parts.Parameters["@menuName"], Is.EqualTo(payload));
    }

    /// <summary>平面菜单按 parentId 组装为与 Java 一致的根节点树。</summary>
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

    /// <summary>叶子 TreeSelect 节点省略 children 属性，匹配 Java JsonInclude(NON_EMPTY)。</summary>
    [Test]
    public void TreeBuilder_OmitsChildrenOnLeafNode()
    {
        var tree = SysMenuTreeBuilder.BuildTreeSelect(
            SysMenuTreeBuilder.BuildTree([new() { MenuId = 2, ParentId = 0, MenuName = "菜单" }]));

        Assert.That(tree[0].Id, Is.EqualTo(2));
        Assert.That(tree[0].Children, Is.Null);
    }

    /// <summary>菜单管理列表必须持有 Java system:menu:list 权限。</summary>
    [Test]
    public void MenuList_RequiresJavaListPermission()
    {
        var method = typeof(SysMenuController).GetMethod(nameof(SysMenuController.List),
            BindingFlags.Instance | BindingFlags.Public);
        var authorize = method?.GetCustomAttribute<AuthorizeAttribute>();

        Assert.That(authorize?.Policy, Is.EqualTo("perm:system:menu:list"));
    }
}
