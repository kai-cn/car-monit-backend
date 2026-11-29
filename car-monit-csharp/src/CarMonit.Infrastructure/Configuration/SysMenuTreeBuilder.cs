/*
 * @description 迁移 Java SysMenuServiceImpl.buildMenuTree/buildMenuTreeSelect 的菜单树构建规则。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>构建 Java 菜单树及 TreeSelect 下拉选项。</summary>
public static class SysMenuTreeBuilder
{
    /// <summary>根据 parentId 将平面菜单列表组装为树；缺失父菜单时将当前节点作为根节点。</summary>
    /// <param name="menus">SQL 按 parent_id、order_num 排序的菜单平面列表。</param>
    /// <returns>包含子节点的根菜单；输入为空返回空集合。</returns>
    public static IReadOnlyList<SysMenu> BuildTree(IReadOnlyList<SysMenu> menus)
    {
        ArgumentNullException.ThrowIfNull(menus);
        var nodes = menus
            .Where(menu => menu.MenuId.HasValue)
            .ToDictionary(menu => menu.MenuId!.Value, menu =>
            {
                menu.Children = [];
                return menu;
            });
        var roots = new List<SysMenu>();
        foreach (var menu in menus)
        {
            if (!menu.MenuId.HasValue || !nodes.ContainsKey(menu.MenuId.Value))
                continue;
            if (menu.ParentId == 0 || !nodes.TryGetValue(menu.ParentId, out var parent))
                roots.Add(menu);
            else
                parent.Children.Add(menu);
        }

        // 与 Java buildMenuTree 一致：当数据形成环且无根节点时退回原始平面列表，避免递归失控。
        return roots.Count == 0 && nodes.Count > 0 ? menus : roots;
    }

    /// <summary>将菜单树转换成 Java TreeSelect 的 id/label/children 结构。</summary>
    /// <param name="menus">树形菜单。</param>
    /// <returns>叶子节点不包含 children 属性的树选择集合。</returns>
    public static IReadOnlyList<SysMenuTreeSelect> BuildTreeSelect(IReadOnlyList<SysMenu> menus) =>
        menus.Select(menu => new SysMenuTreeSelect
        {
            Id = menu.MenuId ?? 0,
            Label = menu.MenuName,
            Children = menu.Children.Count == 0 ? null : BuildTreeSelect(menu.Children)
        }).ToArray();
}
