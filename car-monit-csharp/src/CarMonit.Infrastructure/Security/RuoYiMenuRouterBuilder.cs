/*
 * @description 等价实现 Java SysMenuServiceImpl.buildMenus/getRouterPath/getComponent 动态路由规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Security;

/// <summary>将 Java SysMenuMapper 的菜单行组装为 RuoYi RouterVo JSON 字典树。</summary>
public static class RuoYiMenuRouterBuilder
{
    /// <summary>按 ParentId 组树并映射成与 RouterVo/MetaVo 对应的字典。</summary>
    /// <param name="menus">SQL 按 parent_id、order_num 排序后的有效菜单。</param>
    /// <returns>根节点动态路由；空菜单返回空集合。</returns>
    public static IReadOnlyList<IReadOnlyDictionary<string, object?>> Build(
        IReadOnlyList<RuoYiMenuRecord> menus)
    {
        ArgumentNullException.ThrowIfNull(menus);
        var nodes = menus.ToDictionary(menu => menu.MenuId, menu => new MenuNode(menu));
        var roots = new List<MenuNode>();
        foreach (var menu in menus)
        {
            var node = nodes[menu.MenuId];
            if (menu.ParentId == 0)
            {
                roots.Add(node);
            }
            else if (nodes.TryGetValue(menu.ParentId, out var parent))
            {
                parent.Children.Add(node);
            }
        }

        return roots.Select(BuildRoute).ToArray();
    }

    private static IReadOnlyDictionary<string, object?> BuildRoute(MenuNode node)
    {
        var menu = node.Menu;
        var isMenuFrame = menu.ParentId == 0 && menu.MenuType == "C" && menu.IsFrame == "1";
        var route = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["path"] = GetRouterPath(menu),
            ["component"] = GetComponent(menu)
        };

        var name = isMenuFrame ? "" : Capitalize(menu.Path);
        if (!string.IsNullOrEmpty(name)) route["name"] = name;
        if (menu.Visible == "1") route["hidden"] = true;

        if (node.Children.Count > 0 && menu.MenuType == "M")
        {
            route["alwaysShow"] = true;
            route["redirect"] = "noRedirect";
            route["children"] = node.Children.Select(BuildRoute).ToArray();
        }
        else if (isMenuFrame)
        {
            route["children"] = new[]
            {
                (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["path"] = menu.Path,
                    ["component"] = menu.Component,
                    ["name"] = Capitalize(menu.Path),
                    ["meta"] = BuildMeta(menu)
                }
            };
        }

        if (!isMenuFrame) route["meta"] = BuildMeta(menu);
        return route;
    }

    private static IReadOnlyDictionary<string, object?> BuildMeta(RuoYiMenuRecord menu)
    {
        var meta = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["title"] = menu.MenuName
        };
        if (!string.IsNullOrEmpty(menu.Icon)) meta["icon"] = menu.Icon;
        if (menu.IsCache == "1") meta["noCache"] = true;
        return meta;
    }

    private static string GetRouterPath(RuoYiMenuRecord menu)
    {
        if (menu.ParentId == 0 && menu.MenuType == "M" && menu.IsFrame == "1")
            return "/" + menu.Path;
        if (menu.ParentId == 0 && menu.MenuType == "C" && menu.IsFrame == "1")
            return "/";
        return menu.Path;
    }

    private static string GetComponent(RuoYiMenuRecord menu)
    {
        var isMenuFrame = menu.ParentId == 0 && menu.MenuType == "C" && menu.IsFrame == "1";
        if (!string.IsNullOrEmpty(menu.Component) && !isMenuFrame) return menu.Component;
        if (string.IsNullOrEmpty(menu.Component) && menu.ParentId != 0 && menu.MenuType == "M")
            return "ParentView";
        return "Layout";
    }

    private static string Capitalize(string value) =>
        string.IsNullOrEmpty(value) ? value :
            char.ToUpperInvariant(value[0]) + value[1..];

    private sealed class MenuNode(RuoYiMenuRecord menu)
    {
        public RuoYiMenuRecord Menu { get; } = menu;
        public List<MenuNode> Children { get; } = [];
    }
}
