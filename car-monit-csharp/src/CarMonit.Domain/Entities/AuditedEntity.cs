/**
 * @description 映射 Java BasePlusEntityInputNew 的公共审计字段，供迁移 DTO 复用。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>
/// 对应 Java BasePlusEntityInputNew 的基础字段。
/// </summary>
/// <remarks>
/// DelFlag 的 0/1 逻辑删除语义属于持久化层；DTO 本身不会自动删除数据。
/// 时间值按 Java 字符串格式序列化，不隐式转换为 UTC。
/// </remarks>
public abstract class AuditedEntity
{
    /// <summary>业务记录主键。</summary>
    /// <value>允许为 null，以兼容创建请求尚未生成主键的情况。</value>
    public string? Id { get; set; }

    /// <summary>创建人所在单位或科室 ID。</summary>
    /// <value>与 Java Long 对应。</value>
    public long? EpsId { get; set; }

    /// <summary>逻辑删除标记。</summary>
    /// <value>Java 约定 0 表示存在、1 表示删除；不代表 C# DTO 会执行删除。</value>
    public string? DelFlag { get; set; }

    /// <summary>创建记录的用户 ID。</summary>
    /// <value>与 Java Long 对应。</value>
    public long? CreateBy { get; set; }

    /// <summary>记录创建时间。</summary>
    /// <value>序列化格式为 yyyy-MM-dd HH:mm:ss。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }

    /// <summary>最后更新记录的用户 ID。</summary>
    /// <value>与 Java Long 对应。</value>
    public long? UpdateBy { get; set; }

    /// <summary>最后更新时间。</summary>
    /// <value>序列化格式为 yyyy-MM-dd HH:mm:ss。</value>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }

    /// <summary>业务排序值。</summary>
    /// <value>未提供时为 null。</value>
    public int? Sort { get; set; }

    /// <summary>租户 ID。</summary>
    /// <value>未提供时为 null。</value>
    public long? TenantId { get; set; }
}
