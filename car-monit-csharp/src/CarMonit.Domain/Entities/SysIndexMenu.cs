/*
 * @description 映射 Java BaseUuidEntity 与 sys_index_menu 常用菜单收藏记录。
 * @author GPT-6
 * @date 2026-11-29 23:20:00
 */
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysIndexMenu 与 sys_index_menu 表，ID 使用 32 位无连字符 UUID。</summary>
public sealed class SysIndexMenu
{
    /// <summary>收藏记录 UUID 主键。</summary>
    public string? Id { get; set; }
    /// <summary>收藏所属用户主键。</summary>
    public long? UserId { get; set; }
    /// <summary>收藏的前端页面菜单主键。</summary>
    public long? MenuId { get; set; }
    /// <summary>收藏排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>创建人所在单位/科室 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>删除标志：0 有效、1 已删除。</summary>
    public string? DelFlag { get; set; }
    /// <summary>创建人用户 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>更新人用户 ID。</summary>
    public long? UpdateBy { get; set; }
    /// <summary>更新时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>菜单显示名称。</summary>
    public string? MenuName { get; set; }
    /// <summary>父级菜单显示名称。</summary>
    public string? MenuName2 { get; set; }
    /// <summary>收藏菜单前端路径。</summary>
    public string? MenuUrl { get; set; }
    /// <summary>批量收藏菜单 ID 字符串，逗号分隔。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MenuIds { get; set; }
}
