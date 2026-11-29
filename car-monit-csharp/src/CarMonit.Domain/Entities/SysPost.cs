/*
 * @description 映射 Java sys_post 岗位实体及其 Excel/API 字段。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using System.ComponentModel.DataAnnotations;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysPost 与后台业务库 sys_post 表。</summary>
public sealed class SysPost
{
    /// <summary>岗位主键。</summary>
    /// <value>数据库自增主键；新增时通常为 null。</value>
    public long? PostId { get; set; }

    /// <summary>岗位编码。</summary>
    /// <value>最多 64 个字符，必须填写。</value>
    [Required(ErrorMessage = "岗位编码不能为空")]
    [StringLength(64, ErrorMessage = "岗位编码长度不能超过64个字符")]
    public string PostCode { get; set; } = "";

    /// <summary>岗位名称。</summary>
    /// <value>最多 50 个字符，必须填写。</value>
    [Required(ErrorMessage = "岗位名称不能为空")]
    [StringLength(50, ErrorMessage = "岗位名称长度不能超过50个字符")]
    public string PostName { get; set; } = "";

    /// <summary>岗位显示顺序。</summary>
    /// <value>兼容 Java String 类型，必须填写。</value>
    [Required(ErrorMessage = "显示顺序不能为空")]
    public string PostSort { get; set; } = "0";

    /// <summary>岗位状态：0 正常、1 停用。</summary>
    /// <value>兼容 Java 字符串状态字段。</value>
    public string Status { get; set; } = "0";

    /// <summary>岗位是否已分配给当前用户。</summary>
    /// <value>默认 false；只在用户岗位选择场景中使用。</value>
    public bool Flag { get; set; }

    /// <summary>创建人登录名。</summary>
    /// <value>由当前认证主体写入。</value>
    public string? CreateBy { get; set; }

    /// <summary>创建时间。</summary>
    /// <value>数据库时间戳；对外 JSON 使用 Java 毫秒时间戳。</value>
    [System.Text.Json.Serialization.JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }

    /// <summary>更新人登录名。</summary>
    /// <value>未更新时为 null。</value>
    public string? UpdateBy { get; set; }

    /// <summary>更新时间。</summary>
    /// <value>未更新时为 null。</value>
    [System.Text.Json.Serialization.JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }

    /// <summary>岗位备注。</summary>
    /// <value>允许为 null。</value>
    public string? Remark { get; set; }
}
