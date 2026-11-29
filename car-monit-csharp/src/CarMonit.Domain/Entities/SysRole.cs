/*
 * @description 映射 Java SysRole 与 sys_role 及授权输入字段。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.ComponentModel.DataAnnotations;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>RuoYi 系统角色实体。</summary>
public sealed class SysRole
{
    /// <summary>角色主键。</summary>
    public long? RoleId { get; set; }
    /// <summary>角色名称。</summary>
    [Required, StringLength(30)]
    public string RoleName { get; set; } = "";
    /// <summary>角色权限标识。</summary>
    [Required, StringLength(100)]
    public string RoleKey { get; set; } = "";
    /// <summary>角色排序值，兼容 Java 字符串字段。</summary>
    [Required, StringLength(10)]
    public string RoleSort { get; set; } = "0";
    /// <summary>数据范围：1 全部、2 自定义、3 本部门、4 本部门及以下、5 仅本人。</summary>
    public string DataScope { get; set; } = "1";
    /// <summary>菜单树父子节点是否严格勾选。</summary>
    public bool MenuCheckStrictly { get; set; }
    /// <summary>部门树父子节点是否严格勾选。</summary>
    public bool DeptCheckStrictly { get; set; }
    /// <summary>角色状态：0 正常、1 停用。</summary>
    public string Status { get; set; } = "0";
    /// <summary>逻辑删除：0 存在、2 已删除。</summary>
    public string DelFlag { get; set; } = "0";
    /// <summary>是否超级管理员角色，固定以 roleId=1 判定。</summary>
    public bool IsAdmin => RoleId == 1;
    /// <summary>角色菜单关联主键集合。</summary>
    public IReadOnlyList<long> MenuIds { get; set; } = [];
    /// <summary>自定义数据范围的部门主键集合。</summary>
    public IReadOnlyList<long> DeptIds { get; set; } = [];
    /// <summary>当前用户是否已拥有该角色。</summary>
    public bool Flag { get; set; }
    /// <summary>创建人。</summary>
    public string? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>更新人。</summary>
    public string? UpdateBy { get; set; }
    /// <summary>更新时间。</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    /// <summary>角色备注。</summary>
    public string? Remark { get; set; }
}
