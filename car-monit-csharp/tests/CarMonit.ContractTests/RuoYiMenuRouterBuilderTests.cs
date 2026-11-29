/*
 * @description 验证 RuoYi /getRouters 的目录嵌套、外链路由与 MetaVo 映射。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Security;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 Java SysMenuServiceImpl.buildMenus 的路由构建规则。</summary>
[TestFixture]
public sealed class RuoYiMenuRouterBuilderTests
{
    /// <summary>目录路由使用 Layout，子菜单按父子关系嵌套并映射 noCache/hidden。</summary>
    [Test]
    public void Build_MapsDirectoryAndNestedMenu()
    {
        RuoYiMenuRecord[] menus =
        [
            new(1, 0, "系统管理", "1", "system", null, "1", "0", "M", "0", "system"),
            new(2, 1, "用户管理", "1", "user", "system/user/index", "1", "1", "C", "1", "user")
        ];

        var routes = RuoYiMenuRouterBuilder.Build(menus);

        Assert.That(routes, Has.Count.EqualTo(1));
        Assert.That(routes[0]["path"], Is.EqualTo("/system"));
        Assert.That(routes[0]["component"], Is.EqualTo("Layout"));
        Assert.That(routes[0]["alwaysShow"], Is.EqualTo(true));
        var children = (IReadOnlyList<IReadOnlyDictionary<string, object?>>)routes[0]["children"]!;
        Assert.That(children[0]["path"], Is.EqualTo("user"));
        Assert.That(children[0]["component"], Is.EqualTo("system/user/index"));
        Assert.That(children[0]["hidden"], Is.EqualTo(true));
        var meta = (IReadOnlyDictionary<string, object?>)children[0]["meta"]!;
        Assert.That(meta["noCache"], Is.EqualTo(true));
    }

    /// <summary>顶层内链菜单映射为根 Layout + 内层组件路由。</summary>
    [Test]
    public void Build_MapsRootFrameMenuToChildRoute()
    {
        RuoYiMenuRecord[] menus =
        [
            new(9, 0, "在线文档", "2", "docs", "https://docs.example.invalid", "1", "0", "C", "0", "link")
        ];

        var route = RuoYiMenuRouterBuilder.Build(menus)[0];

        Assert.That(route["path"], Is.EqualTo("/"));
        Assert.That(route["component"], Is.EqualTo("Layout"));
        Assert.That(route.ContainsKey("meta"), Is.False);
        var children = (IReadOnlyList<IReadOnlyDictionary<string, object?>>)route["children"]!;
        Assert.That(children[0]["path"], Is.EqualTo("docs"));
        Assert.That(children[0]["component"], Is.EqualTo("https://docs.example.invalid"));
    }
}
