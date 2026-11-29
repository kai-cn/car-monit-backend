/*
 * @description 表示 Java SysMenuMapper 返回的动态路由菜单记录。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Security;

/// <summary>RuoYi 菜单/目录记录，仅包含构建前端动态路由需要的字段。</summary>
/// <param name="MenuId">菜单主键。</param>
/// <param name="ParentId">父菜单主键。</param>
/// <param name="MenuName">菜单显示名称。</param>
/// <param name="OrderNum">同级显示顺序。</param>
/// <param name="Path">前端路由 path。</param>
/// <param name="Component">前端组件标识。</param>
/// <param name="IsFrame">Java 是否外链/框架标志。</param>
/// <param name="IsCache">Java 页面缓存标志。</param>
/// <param name="MenuType">M 目录、C 菜单、F 按钮。</param>
/// <param name="Visible">0 显示，1 隐藏。</param>
/// <param name="Icon">菜单图标。</param>
public sealed record RuoYiMenuRecord(
    long MenuId, long ParentId, string MenuName, string OrderNum, string Path,
    string? Component, string IsFrame, string IsCache, string MenuType, string Visible, string? Icon);
