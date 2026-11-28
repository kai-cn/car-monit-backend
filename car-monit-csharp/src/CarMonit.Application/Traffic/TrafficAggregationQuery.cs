/*
 * @description 定义 API 分组统计的时间、筛选和 Top-N 查询 DTO。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>分组统计查询请求。</summary>
public sealed record TrafficAggregationQuery
{
    /// <summary>要统计的事实表。</summary>
    /// <value>支持 snapshot、fee 和 trail 三类枚举映射。</value>
    public TrafficDataTable Table { get; init; }

    /// <summary>统计开始时间。</summary>
    /// <value>必填，按 Asia/Shanghai 解释无时区值。</value>
    public required string StartTime { get; init; }

    /// <summary>统计结束时间。</summary>
    /// <value>必填，日期值按当天结束处理。</value>
    public required string EndTime { get; init; }

    /// <summary>分组字段。</summary>
    /// <value>必须由 API 端按允许的维度字段白名单验证。</value>
    public required string GroupBy { get; init; }

    /// <summary>用于计数的字段。</summary>
    /// <value>可为空，表示按文档数聚合。</value>
    public string? CountField { get; init; }

    /// <summary>车牌和五类名称维度的可选筛选条件。</summary>
    /// <value>键名仅接受 platenumber/orgname/sectionname/roadname/gantryname/tollname。</value>
    public IReadOnlyDictionary<string, string> FuzzyFields { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>最多返回的分组数量。</summary>
    /// <value>默认 100；必须大于零，最终字段白名单和数据限制由 API 再次验证。</value>
    public int TopN { get; init; } = 100;
}

/// <summary>API 返回的分组统计数据。</summary>
public sealed class TrafficAggregationResult
{
    /// <summary>请求的事实表。</summary>
    public TrafficDataTable Table { get; init; }

    /// <summary>请求的分组字段。</summary>
    public string GroupBy { get; init; } = "";

    /// <summary>分组键与聚合记录数的映射。</summary>
    public IReadOnlyDictionary<string, long> Counts { get; init; } =
        new Dictionary<string, long>(StringComparer.Ordinal);

    /// <summary>API 返回的业务状态码。</summary>
    public int Code { get; init; } = 200;

    /// <summary>API 返回的耗时（如果接口提供）。</summary>
    public long? TookMs { get; init; }
}
