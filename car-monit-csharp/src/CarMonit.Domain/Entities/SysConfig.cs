/*
 * @description 映射 Java SysConfig 参数配置实体及请求校验。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java sys_config 参数配置表。</summary>
public sealed class SysConfig
{
    /// <summary>参数主键。</summary>
    /// <value>数据库自增主键；创建前允许为空。</value>
    public long? ConfigId { get; set; }

    /// <summary>参数名称。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "参数名称不能为空")]
    [StringLength(100, ErrorMessage = "参数名称不能超过100个字符")]
    public string ConfigName { get; set; } = "";

    /// <summary>参数键名。</summary>
    /// <value>必填，最长 100 个字符。</value>
    [Required(ErrorMessage = "参数键名长度不能为空")]
    [StringLength(100, ErrorMessage = "参数键名长度不能超过100个字符")]
    public string ConfigKey { get; set; } = "";

    /// <summary>参数键值。</summary>
    /// <value>必填，最长 500 个字符。</value>
    [Required(ErrorMessage = "参数键值不能为空")]
    [StringLength(500, ErrorMessage = "参数键值长度不能超过500个字符")]
    public string ConfigValue { get; set; } = "";

    /// <summary>系统内置标志。</summary>
    /// <value>Y 表示内置参数不可删除，N 表示可维护。</value>
    public string ConfigType { get; set; } = "N";

    /// <summary>创建人。</summary>
    /// <value>RuoYi 登录用户名。</value>
    public string? CreateBy { get; set; }

    /// <summary>创建时间。</summary>
    /// <value>以数据库时区返回，按 Java 时间格式序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }

    /// <summary>更新人。</summary>
    /// <value>RuoYi 登录用户名。</value>
    public string? UpdateBy { get; set; }

    /// <summary>更新时间。</summary>
    /// <value>以数据库时区返回，按 Java 时间格式序列化。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }

    /// <summary>备注。</summary>
    /// <value>可空文本。</value>
    public string? Remark { get; set; }
}
