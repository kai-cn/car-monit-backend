/*
 * @description 映射 Java SysNotice 与 sys_notice 通知公告表字段。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using System.Text.Json.Serialization;
using CarMonit.Domain.Serialization;

namespace CarMonit.Domain.Entities;

/// <summary>对应 Java SysNotice 与后台业务库 sys_notice 表。</summary>
public sealed class SysNotice
{
    /// <summary>公告主键。</summary>
    public long? NoticeId { get; set; }
    /// <summary>公告标题。</summary>
    public string? NoticeTitle { get; set; }
    /// <summary>公告类型：1 通知、2 公告。</summary>
    public string? NoticeType { get; set; } = "1";
    /// <summary>富文本公告内容。</summary>
    public string? NoticeContent { get; set; }
    /// <summary>公告状态：0 正常、1 关闭。</summary>
    public string? Status { get; set; } = "0";
    /// <summary>创建人用户 ID 字符串。</summary>
    public string? CreateBy { get; set; }
    /// <summary>创建时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? CreateTime { get; set; }
    /// <summary>更新人用户 ID 字符串。</summary>
    public string? UpdateBy { get; set; }
    /// <summary>更新时间。</summary>
    [JsonConverter(typeof(JavaTimestampJsonConverter))]
    public DateTime? UpdateTime { get; set; }
    /// <summary>公告备注。</summary>
    public string? Remark { get; set; }
    /// <summary>接收公告的业务用户或对象 ID。</summary>
    public string? BussId { get; set; }
    /// <summary>业务对象显示名称。</summary>
    public string? BussName { get; set; }
    /// <summary>所属租户 ID；100 表示公共公告。</summary>
    public long? TenantId { get; set; }
}
