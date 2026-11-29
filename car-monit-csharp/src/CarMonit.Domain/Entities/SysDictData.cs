/*
 * @description 映射 Java SysDictData 字典数据实体及约束。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java sys_dict_data 字典数据表。</summary>
public sealed class SysDictData
{
    /// <summary>字典编码。</summary>
    /// <value>数据库自增主键。</value>
    public long? DictCode { get; set; }

    /// <summary>字典排序。</summary>
    /// <value>按升序决定下拉选项顺序。</value>
    public long DictSort { get; set; }

    /// <summary>字典标签。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "字典标签不能为空")]
    [StringLength(100, ErrorMessage = "字典标签长度不能超过100个字符")]
    public string DictLabel { get; set; } = "";

    /// <summary>字典键值。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "字典键值不能为空")]
    [StringLength(100, ErrorMessage = "字典键值长度不能超过100个字符")]
    public string DictValue { get; set; } = "";

    /// <summary>字典类型。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "字典类型不能为空")]
    [StringLength(100, ErrorMessage = "字典类型长度不能超过100个字符")]
    public string DictType { get; set; } = "";

    /// <summary>其他样式扩展。</summary>
    /// <value>CSS class，可空。</value>
    [StringLength(100, ErrorMessage = "样式属性长度不能超过100个字符")]
    public string? CssClass { get; set; }

    /// <summary>表格字典样式。</summary>
    /// <value>可空样式标识。</value>
    public string? ListClass { get; set; }

    /// <summary>是否默认。</summary>
    /// <value>Y 是，N 否。</value>
    public string IsDefault { get; set; } = "N";

    /// <summary>是否默认的 Java 兼容布尔属性。</summary>
    /// <value>当 isDefault 为 Y 时为 true。</value>
    [JsonPropertyName("default")]
    public bool Default => string.Equals(IsDefault, "Y", StringComparison.Ordinal);

    /// <summary>启用状态。</summary>
    /// <value>0 正常，1 停用。</value>
    public string Status { get; set; } = "0";

    /// <summary>创建人。</summary>
    /// <value>RuoYi 登录用户名。</value>
    public string? CreateBy { get; set; }

    /// <summary>创建时间。</summary>
    /// <value>数据库时间值，按 Java 时间戳规则序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }

    /// <summary>更新人。</summary>
    /// <value>RuoYi 登录用户名。</value>
    public string? UpdateBy { get; set; }

    /// <summary>更新时间。</summary>
    /// <value>数据库时间值，按 Java 时间戳规则序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }

    /// <summary>备注。</summary>
    /// <value>可空业务说明。</value>
    public string? Remark { get; set; }
}
