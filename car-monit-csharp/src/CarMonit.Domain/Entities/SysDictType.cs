/*
 * @description 映射 Java SysDictType 字典类型实体及输入校验。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java sys_dict_type 字典类型表。</summary>
public sealed class SysDictType
{
    /// <summary>字典主键。</summary>
    /// <value>数据库自增主键。</value>
    public long? DictId { get; set; }

    /// <summary>字典名称。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "字典名称不能为空")]
    [StringLength(100, ErrorMessage = "字典名称不能超过100个字符")]
    public string DictName { get; set; } = "";

    /// <summary>字典类型编码。</summary>
    /// <value>必填，最长 100 个字符，作为字典数据与缓存的关联键。</value>
    [Required(ErrorMessage = "字典类型不能为空")]
    [StringLength(100, ErrorMessage = "字典类型不能超过100个字符")]
    public string DictType { get; set; } = "";

    /// <summary>字典状态。</summary>
    /// <value>0 正常，1 停用。</value>
    public string Status { get; set; } = "0";

    /// <summary>创建人。</summary>
    /// <value>登录用户名。</value>
    public string? CreateBy { get; set; }

    /// <summary>创建时间。</summary>
    /// <value>数据库时间值，按 Java 毫秒时间戳规则序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }

    /// <summary>更新人。</summary>
    /// <value>登录用户名。</value>
    public string? UpdateBy { get; set; }

    /// <summary>更新时间。</summary>
    /// <value>数据库时间值，按 Java 毫秒时间戳规则序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }

    /// <summary>备注。</summary>
    /// <value>可空说明。</value>
    public string? Remark { get; set; }
}
