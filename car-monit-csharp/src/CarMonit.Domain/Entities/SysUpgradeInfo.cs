/*
 * @description 映射 Java SysUpgradeInfo 与 sys_upgrade_info 系统升级记录表。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysUpgradeInfo 与后台业务库 sys_upgrade_info 表。</summary>
public sealed class SysUpgradeInfo
{
    /// <summary>升级记录 UUID 主键。</summary>
    public string? Id { get; set; }
    /// <summary>升级版本号。</summary>
    public string? Ver { get; set; }
    /// <summary>升级说明正文。</summary>
    public string? Info { get; set; }
    /// <summary>备用筛选字段；数值 1 表示当前最新版本标记。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>创建人所在单位或科室 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>软删除标志：0 有效、1 已删除。</summary>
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
    /// <summary>所属租户 ID。</summary>
    public long? TenantId { get; set; }
}
