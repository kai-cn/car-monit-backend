/*
 * @description 映射 Java sys_menu 菜单/目录/按钮实体与菜单树节点。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysMenu 与后台业务库 sys_menu 表。</summary>
public sealed class SysMenu
{
    /// <summary>菜单主键。</summary>
    public long? MenuId { get; set; }
    /// <summary>菜单名称。</summary>
    [Required(ErrorMessage = "菜单名称不能为空")]
    [StringLength(50, ErrorMessage = "菜单名称长度不能超过50个字符")]
    public string MenuName { get; set; } = "";
    /// <summary>父级菜单名称；Java Mapper 列表投影未选择此列，默认 null。</summary>
    public string? ParentName { get; set; }
    /// <summary>父菜单主键，根节点为 0。</summary>
    public long ParentId { get; set; }
    /// <summary>菜单显示顺序。</summary>
    [Required(ErrorMessage = "显示顺序不能为空")]
    public string OrderNum { get; set; } = "0";
    /// <summary>前端路由地址。</summary>
    [StringLength(200, ErrorMessage = "路由地址不能超过200个字符")]
    public string? Path { get; set; }
    /// <summary>前端组件路径。</summary>
    [StringLength(200, ErrorMessage = "组件路径不能超过200个字符")]
    public string? Component { get; set; }
    /// <summary>是否为外链：0 是、1 否。</summary>
    public string IsFrame { get; set; } = "1";
    /// <summary>是否缓存：0 缓存、1 不缓存。</summary>
    public string IsCache { get; set; } = "0";
    /// <summary>类型：M 目录、C 菜单、F 按钮。</summary>
    [Required(ErrorMessage = "菜单类型不能为空")]
    public string MenuType { get; set; } = "M";
    /// <summary>显示状态：0 显示、1 隐藏。</summary>
    public string Visible { get; set; } = "0";
    /// <summary>菜单状态：0 正常、1 停用。</summary>
    public string Status { get; set; } = "0";
    /// <summary>权限标识，多个标识可用逗号分隔。</summary>
    [StringLength(100, ErrorMessage = "权限标识长度不能超过100个字符")]
    public string? Perms { get; set; }
    /// <summary>菜单图标。</summary>
    public string? Icon { get; set; }
    /// <summary>创建人。</summary>
    public string? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>更新人。</summary>
    public string? UpdateBy { get; set; }
    /// <summary>更新时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>树节点子菜单；平面列表通常为空。</summary>
    public List<SysMenu> Children { get; set; } = [];
}
