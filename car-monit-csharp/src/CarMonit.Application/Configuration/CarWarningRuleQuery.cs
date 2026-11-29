namespace CarMonit.Application.Configuration;

/// <summary>car_warning_rule 查询字段集合，与 Java CarWarningRuleMapper.xml 条件对齐。</summary>
public sealed class CarWarningRuleQuery
{
    /// <summary>规则主键精确筛选。</summary>
    public string? Id { get; set; }

    /// <summary>规则名称包含匹配。</summary>
    public string? RuleName { get; set; }

    /// <summary>预警范围 ID 精确筛选。</summary>
    public string? NoticeRangeId { get; set; }

    /// <summary>预警范围名称包含匹配；对应历史拼写 notice_range_anme。</summary>
    public string? NoticeRangeAnme { get; set; }

    /// <summary>通知内容精确筛选。</summary>
    public string? Notice { get; set; }

    /// <summary>通知方式精确筛选。</summary>
    public string? NoticeType { get; set; }

    /// <summary>通知人员 ID 精确筛选。</summary>
    public string? NoticeUserId { get; set; }

    /// <summary>通知人员名称包含匹配。</summary>
    public string? NoticeUserName { get; set; }

    /// <summary>所属机构 ID 精确筛选。</summary>
    public string? OrgId { get; set; }

    /// <summary>所属机构名称包含匹配。</summary>
    public string? OrgName { get; set; }

    /// <summary>备用字段一精确筛选。</summary>
    public string? BackCol1 { get; set; }

    /// <summary>备用字段二精确筛选。</summary>
    public string? BackCol2 { get; set; }

    /// <summary>状态精确筛选。</summary>
    public string? Status { get; set; }

    /// <summary>业务排序精确筛选。</summary>
    public int? Sort { get; set; }

    /// <summary>创建单位精确筛选。</summary>
    public long? EpsId { get; set; }

    /// <summary>租户精确筛选。</summary>
    public long? TenantId { get; set; }

    /// <summary>创建用户精确筛选。</summary>
    public long? CreateBy { get; set; }

    /// <summary>创建时间开始日（包含）。</summary>
    public string? ApplyTime1 { get; set; }

    /// <summary>创建时间结束日（包含整日）。</summary>
    public string? ApplyTime2 { get; set; }
}
