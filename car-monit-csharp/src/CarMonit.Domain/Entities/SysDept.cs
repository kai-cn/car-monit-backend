/*
 * @description 映射 Java sys_dept 单位/部门实体，保留租户、机构编码和树形字段。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysDept 与 sys_dept 表。</summary>
public sealed class SysDept
{
    /// <summary>部门主键。</summary>
    public long? DeptId { get; set; }
    /// <summary>父部门主键；根节点为 0。</summary>
    public long? ParentId { get; set; }
    /// <summary>祖级部门 ID 列表，逗号分隔。</summary>
    public string? Ancestors { get; set; }
    /// <summary>部门名称。</summary>
    [Required(ErrorMessage = "部门名称不能为空")]
    [StringLength(30, ErrorMessage = "部门名称长度不能超过30个字符")]
    public string DeptName { get; set; } = "";
    /// <summary>部门显示顺序，兼容 Java String 字段。</summary>
    [Required(ErrorMessage = "显示顺序不能为空")]
    [StringLength(10)]
    public string OrderNum { get; set; } = "0";
    /// <summary>负责人用户 ID。</summary>
    public long? LeaderId { get; set; }
    /// <summary>负责人姓名。</summary>
    [StringLength(50)]
    public string? Leader { get; set; }
    /// <summary>分管领导用户 ID。</summary>
    public long? FgldId { get; set; }
    /// <summary>分管领导姓名。</summary>
    [StringLength(50)]
    public string? FgldName { get; set; }
    /// <summary>开户行名称。</summary>
    [StringLength(100)]
    public string? BankName { get; set; }
    /// <summary>银行账号。</summary>
    [StringLength(100)]
    public string? Account { get; set; }
    /// <summary>统一社会信用代码。</summary>
    [StringLength(50)]
    public string? SocialCode { get; set; }
    /// <summary>上级或邮政编码字段，遵循 Java legacy 命名。</summary>
    [StringLength(50)]
    public string? PostalCode { get; set; }
    /// <summary>通讯地址。</summary>
    [StringLength(255)]
    public string? Address { get; set; }
    /// <summary>联系电话。</summary>
    [StringLength(11, ErrorMessage = "联系电话长度不能超过11个字符")]
    public string? Phone { get; set; }
    /// <summary>电子邮箱。</summary>
    [EmailAddress(ErrorMessage = "邮箱格式不正确")]
    [StringLength(50, ErrorMessage = "邮箱长度不能超过50个字符")]
    public string? Email { get; set; }
    /// <summary>部门状态：0 正常、1 停用。</summary>
    public string Status { get; set; } = "0";
    /// <summary>是否具有招标资格：0 否、1 是。</summary>
    public string IsZbzg { get; set; } = "0";
    /// <summary>是否为独立单位：0 部门、1 单位。</summary>
    public string IsUint { get; set; } = "0";
    /// <summary>部门树层级，根单位为 1。</summary>
    public int? TreeLeavel { get; set; }
    /// <summary>层级编码，采用父编码加三位序号。</summary>
    public string? SubCode { get; set; }
    /// <summary>部门简称。</summary>
    [StringLength(100)]
    public string? DeptJc { get; set; }
    /// <summary>逻辑删除：0 存在、2 已删除。</summary>
    public string DelFlag { get; set; } = "0";
    /// <summary>父部门名称（列表可选字段）。</summary>
    public string? ParentName { get; set; }
    /// <summary>所属租户/单位 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>查询标志：myDept、sjzbDept、isUint、allDept、onlyMyDept。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Flag { get; set; }
    /// <summary>sjzbDept 查询用的单位标识。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DataId { get; set; }
    /// <summary>按当前节点及子节点的 sub_code 前缀筛选。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DeptSubCode { get; set; }
    /// <summary>创建人登录名。</summary>
    public string? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>更新人登录名。</summary>
    public string? UpdateBy { get; set; }
    /// <summary>更新时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    /// <summary>子部门树集合。</summary>
    public List<SysDept> Children { get; set; } = [];
}

/// <summary>部门下拉树节点，对应 Java TreeSelect。</summary>
public sealed class SysDeptTreeSelect
{
    /// <summary>部门主键。</summary>
    public long Id { get; init; }
    /// <summary>部门显示名称。</summary>
    public string Label { get; init; } = "";
    /// <summary>子部门节点。</summary>
    public IReadOnlyList<SysDeptTreeSelect> Children { get; init; } = [];
}
