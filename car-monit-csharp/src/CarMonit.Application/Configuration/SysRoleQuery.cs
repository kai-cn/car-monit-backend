/*
 * @description 定义 Java SysRoleMapper.selectRoleList 的筛选条件及创建时间窗口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>系统角色列表筛选项。</summary>
public sealed class SysRoleQuery
{
    /// <summary>角色主键精确筛选。</summary>
    public long? RoleId { get; set; }
    /// <summary>角色名称包含筛选。</summary>
    public string? RoleName { get; set; }
    /// <summary>角色权限标识精确筛选。</summary>
    public string? RoleKey { get; set; }
    /// <summary>角色状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>创建日期起始边界。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>创建日期结束边界。</summary>
    public DateTime? EndTime { get; set; }
}
