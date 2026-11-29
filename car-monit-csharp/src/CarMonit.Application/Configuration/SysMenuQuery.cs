/*
 * @description 定义 Java SysMenuMapper.selectMenuList 的菜单查询筛选条件。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>菜单管理查询参数；只允许菜单名称包含匹配和显示/启用状态精确筛选。</summary>
public sealed class SysMenuQuery
{
    /// <summary>菜单名称包含筛选。</summary>
    public string? MenuName { get; set; }
    /// <summary>显示状态精确筛选：0 显示、1 隐藏。</summary>
    public string? Visible { get; set; }
    /// <summary>菜单状态精确筛选：0 正常、1 停用。</summary>
    public string? Status { get; set; }
}
