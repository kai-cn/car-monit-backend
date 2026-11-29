/*
 * @description 定义 Java SysIndexMenuMapper.selectSysIndexMenuList 的名称筛选条件。
 * @author GPT-6
 * @date 2026-11-29 23:20:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>常用菜单候选查询筛选项，当前用户 ID 由服务端认证上下文注入。</summary>
public sealed class SysIndexMenuQuery
{
    /// <summary>子级菜单名称包含筛选。</summary>
    public string? MenuName { get; set; }
    /// <summary>父级菜单名称包含筛选。</summary>
    public string? MenuName2 { get; set; }
}
