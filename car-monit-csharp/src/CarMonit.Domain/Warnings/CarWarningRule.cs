using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Warnings;

/// <summary>映射 Java car_warning_rule 预警通知规则表。</summary>
public sealed class CarWarningRule : AuditedEntity
{
    /// <summary>预警规则名称。</summary>
    public string? RuleName { get; set; }

    /// <summary>预警范围 ID，多个路段/区域 ID 用逗号分隔。</summary>
    public string? NoticeRangeId { get; set; }

    /// <summary>预警范围显示名称；保留 Java 数据列 notice_range_anme 的历史拼写。</summary>
    public string? NoticeRangeAnme { get; set; }

    /// <summary>通知内容。</summary>
    public string? Notice { get; set; }

    /// <summary>通知方式字典编码。</summary>
    public string? NoticeType { get; set; }

    /// <summary>被通知人员 ID，多个用户 ID 用逗号分隔。</summary>
    public string? NoticeUserId { get; set; }

    /// <summary>被通知人员显示名称，多个用户名用逗号分隔。</summary>
    public string? NoticeUserName { get; set; }

    /// <summary>所属站/所 ID，可存储多个值。</summary>
    public string? OrgId { get; set; }

    /// <summary>所属站/所名称，可存储多个值。</summary>
    public string? OrgName { get; set; }

    /// <summary>预警规则备用字段一。</summary>
    public string? BackCol1 { get; set; }

    /// <summary>预警规则备用字段二。</summary>
    public string? BackCol2 { get; set; }

    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>规则状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }

    /// <summary>按创建日期过滤的开始日，yyyy-MM-dd。</summary>
    public string? ApplyTime1 { get; set; }

    /// <summary>按创建日期过滤的结束日，yyyy-MM-dd。</summary>
    public string? ApplyTime2 { get; set; }

    /// <summary>用于旧后台展示的创建时间字符串。</summary>
    public string? CreateTimeStr { get; set; }
}
