/*
 * @description 验证 Java SysMenu Bean Validation 和 Controller 的菜单写入前置规则。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>集中执行菜单写入的长度、必填和外链路径约束。</summary>
public static class SysMenuMutationValidator
{
    /// <summary>校验菜单写入字段及外链地址。</summary>
    /// <param name="menu">待创建或更新的菜单。</param>
    /// <param name="requireId">更新时要求提供正数 menuId。</param>
    /// <exception cref="ArgumentNullException">菜单为 null 时抛出。</exception>
    /// <exception cref="ArgumentException">字段不满足 Java 注解或外链规则时抛出。</exception>
    public static void Validate(SysMenu menu, bool requireId)
    {
        ArgumentNullException.ThrowIfNull(menu);
        if (requireId && menu.MenuId is not > 0)
            throw new ArgumentException("修改菜单必须提供 menuId。", nameof(menu));
        if (requireId && menu.MenuId == menu.ParentId)
            throw new ArgumentException($"修改菜单“{menu.MenuName}”失败，上级菜单不能选择自己。", nameof(menu.ParentId));
        if (string.IsNullOrWhiteSpace(menu.MenuName) || menu.MenuName.Length > 50)
            throw new ArgumentException("菜单名称不能为空且不能超过50个字符。", nameof(menu.MenuName));
        if (string.IsNullOrWhiteSpace(menu.OrderNum))
            throw new ArgumentException("显示顺序不能为空。", nameof(menu.OrderNum));
        if (menu.Path?.Length > 200)
            throw new ArgumentException("路由地址不能超过200个字符。", nameof(menu.Path));
        if (menu.Component?.Length > 200)
            throw new ArgumentException("组件路径不能超过200个字符。", nameof(menu.Component));
        if (string.IsNullOrWhiteSpace(menu.MenuType))
            throw new ArgumentException("菜单类型不能为空。", nameof(menu.MenuType));
        if (menu.Perms?.Length > 100)
            throw new ArgumentException("权限标识长度不能超过100个字符。", nameof(menu.Perms));
        if (menu.IsFrame == "0" &&
            !(menu.Path?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true ||
              menu.Path?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true))
            throw new ArgumentException("外链地址必须以http(s)://开头。", nameof(menu.Path));
    }
}

/// <summary>同一父菜单下存在同名菜单。</summary>
public sealed class SysMenuConflictException(string message) : Exception(message);

