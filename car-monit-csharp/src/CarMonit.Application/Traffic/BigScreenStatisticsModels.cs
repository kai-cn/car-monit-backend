/*
 * @description 映射 car-monit-api BigScreenStatVo 与 backend 大屏统计 VO 字段。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Application.Traffic;

/// <summary>逃费类型统计行，对应 Java CarStatisticsVO。</summary>
public sealed class BigScreenEscapeStat
{
    /// <summary>逃费类型码。</summary>
    public string? EscapedType { get; init; }
    /// <summary>逃费类型名称。</summary>
    public string? EscapedTypeName { get; init; }
    /// <summary>涉及车辆数量。</summary>
    public int Number { get; init; }
    /// <summary>逃费金额。</summary>
    public decimal EscapedAmount { get; init; }
}

/// <summary>追缴统计结果，对应 Java CarAuditVO。</summary>
public sealed class BigScreenAuditStat
{
    /// <summary>追缴总次数。</summary>
    public int TotalCount { get; init; }
    /// <summary>追缴已完成次数。</summary>
    public int FinishedCount { get; init; }
    /// <summary>追缴总金额。</summary>
    public decimal TotalAmount { get; init; }
    /// <summary>已完成追缴金额。</summary>
    public decimal FinishedAmount { get; init; }
}

/// <summary>机构堵漏增收统计行，对应 Java incomeStatisticVO。</summary>
public sealed class BigScreenIncomeStat
{
    /// <summary>机构名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>堵漏增收金额。</summary>
    public decimal Amount { get; init; }
    /// <summary>涉及车辆数量。</summary>
    public int CarNum { get; init; }
}

/// <summary>路段预警 Top-N 行，对应 Java TopTenVO。</summary>
public sealed class BigScreenWarningTop
{
    /// <summary>路线编码。</summary>
    public string? RoadCode { get; init; }
    /// <summary>路段名称，API 已按 legacy 口径拼接路线编码。</summary>
    public string? SectionName { get; init; }
    /// <summary>车辆数量。</summary>
    public int CarNum { get; init; }
    /// <summary>排名。</summary>
    public int Rank { get; init; }
    /// <summary>相对排名百分比。</summary>
    public string? Rate { get; init; }
}

/// <summary>实时预警查询条件。</summary>
public sealed record BigScreenWarningQuery
{
    /// <summary>路线编码，支持逗号多值。</summary>
    public string? RoadCode { get; init; }
    /// <summary>路段编码，支持逗号多值。</summary>
    public string? SectionCode { get; init; }
    /// <summary>收费站编码，支持逗号多值。</summary>
    public string? TollCode { get; init; }
    /// <summary>门架编码，支持逗号多值。</summary>
    public string? GantryCode { get; init; }
    /// <summary>服务区编码，支持逗号多值。</summary>
    public string? ServiceAreaCode { get; init; }
    /// <summary>逃费类型，支持逗号多值。</summary>
    public string? EscapedType { get; init; }
    /// <summary>车牌部分查询；非空时至少两字符。</summary>
    public string? CarNo { get; init; }
    /// <summary>抓拍类型哨兵：StationCapture/GantryCapture/ServiceAreaCapture。</summary>
    public string? CaptureType { get; init; }
    /// <summary>最大返回数量；API 上限 100。</summary>
    public int Limit { get; init; } = 100;
}
