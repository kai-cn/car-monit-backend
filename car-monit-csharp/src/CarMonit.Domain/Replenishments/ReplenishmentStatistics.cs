/*
 * @description 定义确认补缴、逃费统计、堵漏增收和单位维度 PC 报表的查询模型。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Domain.Replenishments;

/// <summary>确认补缴和堵漏增收统计的统一筛选条件。</summary>
public sealed class ReplenishmentStatisticsQuery
{
    /// <summary>统计机构 ID；为空表示全域（仍须由 Controller 数据权限范围约束）。</summary>
    public string? OrgId { get; set; }
    /// <summary>机构编码前缀；在 sys_dept.sub_code 上匹配本机构及下级机构。</summary>
    public string? OrgCode { get; set; }
    /// <summary>逃费类型字典编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>开始日期或时间，按 Asia/Shanghai 解释。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>结束日期或时间；日期型结束值包含完整结束日。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>月份筛选 yyyy-MM；用于堵漏增收按月统计。</summary>
    public string? StartDate { get; set; }
    /// <summary>统计维度：suo 按管理所，zhan 按收费站。</summary>
    public string? QueryDateType { get; set; }
    /// <summary>可疑车辆车牌包含匹配。</summary>
    public string? CarNo { get; set; }
}

/// <summary>按逃费类型分组的逃费流水统计。</summary>
public sealed class ReplenishmentEscapeStat
{
    /// <summary>逃费类型字典值。</summary>
    public string? EscapedType { get; init; }
    /// <summary>逃费类型字典标签。</summary>
    public string? EscapedTypeName { get; init; }
    /// <summary>该逃费类型车辆数（按不同车牌去重）。</summary>
    public int Number { get; init; }
    /// <summary>该逃费类型差额金额合计。</summary>
    public decimal EscapedAmount { get; init; }
}

/// <summary>确认补缴或逃费审计的总量统计。</summary>
public sealed class ReplenishmentSummaryStat
{
    /// <summary>涉及车辆数（按车牌去重）。</summary>
    public int Number { get; init; }
    /// <summary>金额合计。</summary>
    public decimal EscapedAmount { get; init; }
    /// <summary>确认单数量；只在确认单统计中赋值。</summary>
    public int? ConfirmCount { get; init; }
}

/// <summary>按单位统计的堵漏增收结果。</summary>
public sealed class ReplenishmentIncomeStat
{
    /// <summary>单位 ID。</summary>
    public string? OrgId { get; init; }
    /// <summary>单位名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>堵漏增收金额。</summary>
    public decimal Amount { get; init; }
    /// <summary>涉及车牌数。</summary>
    public int CarNum { get; init; }
}

/// <summary>PC 端按单位汇总的逃费分类统计结果。</summary>
public sealed class PcCarStatistics
{
    /// <summary>管理中心 ID。</summary>
    public string? OrgId { get; init; }
    /// <summary>管理中心名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>少轴类型 10 车辆数。</summary>
    public int EscapedType10Num { get; set; }
    /// <summary>少轴类型 10 金额。</summary>
    public decimal EscapedType10Amount { get; set; }
    /// <summary>屏蔽类型 20 车辆数。</summary>
    public int EscapedType20Num { get; set; }
    /// <summary>屏蔽类型 20 金额。</summary>
    public decimal EscapedType20Amount { get; set; }
    /// <summary>货车客标类型 30 车辆数。</summary>
    public int EscapedType30Num { get; set; }
    /// <summary>货车客标类型 30 金额。</summary>
    public decimal EscapedType30Amount { get; set; }
    /// <summary>有入无出类型 40 车辆数。</summary>
    public int EscapedType40Num { get; set; }
    /// <summary>有入无出类型 40 金额。</summary>
    public decimal EscapedType40Amount { get; set; }
    /// <summary>绿通换挂类型 50 车辆数。</summary>
    public int EscapedType50Num { get; set; }
    /// <summary>绿通换挂类型 50 金额。</summary>
    public decimal EscapedType50Amount { get; set; }
    /// <summary>其他逃费类型 60 车辆数。</summary>
    public int EscapedType60Num { get; set; }
    /// <summary>其他逃费类型 60 金额。</summary>
    public decimal EscapedType60Amount { get; set; }
    /// <summary>全部类型车辆数总计。</summary>
    public int TotalNum { get; set; }
    /// <summary>全部类型金额总计。</summary>
    public decimal TotalAmount { get; set; }
}

/// <summary>PC 端按单位汇总的补缴增收统计结果。</summary>
public sealed class PcIncomeStatistics
{
    /// <summary>录入单位 ID。</summary>
    public string? OrgId { get; init; }
    /// <summary>录入单位名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>录入/处理金额合计。</summary>
    public decimal Amount { get; init; }
    /// <summary>涉及车辆数。</summary>
    public int CarNum { get; init; }
}

/// <summary>堵漏增收明细记录。</summary>
public sealed class ReplenishmentIncomeDetail
{
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; init; }
    /// <summary>录入单位 ID。</summary>
    public string? OrgId { get; init; }
    /// <summary>录入单位名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>补缴金额。</summary>
    public decimal Amount { get; init; }
    /// <summary>记录创建时间。</summary>
    public DateTime? CreateTime { get; init; }
}