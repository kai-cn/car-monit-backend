/*
 * @description 定义后台向 car-monit-api 查询三张核心大表所需的统一请求与响应 DTO。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Text.Json;

namespace CarMonit.Application.Traffic;

/// <summary>可查询的三类高速公路车辆数据。</summary>
public enum TrafficDataTable
{
    /// <summary>门架抓拍流水表 ods_rt_szdn_snapshot_flow_addcode。</summary>
    Snapshot,

    /// <summary>收费流水表 ods_lwzxsfsj_fee_records_01。</summary>
    Fee,

    /// <summary>历史轨迹表 jl_data01.zdata_trail_fitting。</summary>
    Trail
}

/// <summary>
/// 后台传递给数据层 API 的查询条件。
/// </summary>
/// <remarks>
/// 时间字符串保留 API 的 yyyy-MM-dd HH:mm:ss / yyyy-MM-dd 兼容语义；
/// 维度名称由 API 侧 Redis 小码表解析为编码，事实表不执行五个名称字段的 ngram 模糊检索。
/// </remarks>
public sealed record TrafficDataQuery
{
    /// <summary>查询开始时间。</summary>
    /// <value>必填；按 Asia/Shanghai 解释无时区的日期时间。</value>
    public required string StartTime { get; init; }

    /// <summary>查询结束时间。</summary>
    /// <value>必填；仅日期时由 API 解释为当天结束。</value>
    public required string EndTime { get; init; }

    /// <summary>车牌号筛选值。</summary>
    /// <value>可为空；非空部分车牌至少包含两个字符。收费流水保留车牌颜色后缀。</value>
    public string? PlateNumber { get; init; }

    /// <summary>管理中心名称筛选。</summary>
    /// <value>可为空；API 侧通过组织码表执行 contains 匹配并下推 orgcode。</value>
    public string? OrgName { get; init; }

    /// <summary>路段名称筛选。</summary>
    /// <value>可为空；API 侧通过路段码表解析为 sectioncode。</value>
    public string? SectionName { get; init; }

    /// <summary>路线名称筛选。</summary>
    /// <value>可为空；API 侧通过路线码表解析为 roadcode。</value>
    public string? RoadName { get; init; }

    /// <summary>门架名称筛选。</summary>
    /// <value>可为空；API 侧通过门架码表解析为 gantrycode。</value>
    public string? GantryName { get; init; }

    /// <summary>收费站名称筛选。</summary>
    /// <value>可为空；API 侧通过收费站码表解析为 tollcode。</value>
    public string? TollName { get; init; }

    /// <summary>一基页码。</summary>
    /// <value>默认 1；深页必须改用 PIT/search_after。</value>
    public int PageNum { get; init; } = 1;

    /// <summary>当前页大小。</summary>
    /// <value>默认 20，API 最大允许值为 100。</value>
    public int PageSize { get; init; } = 20;

    /// <summary>已经通过 API 维度码表解析的编码筛选。</summary>
    /// <value>V3 cursor 查询使用；键为 orgcode/sectioncode/roadcode/gantrycode/tollcode。</value>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> DimensionCodes { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Elasticsearch PIT ID。</summary>
    /// <value>深分页续页时传入；首页通常为空。</value>
    public string? PitId { get; init; }

    /// <summary>上一页返回的 search_after 排序值。</summary>
    /// <value>首页为空，后续页必须与 PitId 一起使用。</value>
    public IReadOnlyList<JsonElement> SearchAfter { get; init; } = Array.Empty<JsonElement>();

    /// <summary>是否让 API 保留 PIT 供后续续页使用。</summary>
    /// <value>只有显式采用游标分页时才设置为 true。</value>
    public bool KeepPit { get; init; }

    /// <summary>是否请求总记录数。</summary>
    /// <value>深分页时通常为 false，避免对亿级数据做精确 COUNT。</value>
    public bool NeedTotal { get; init; } = true;

    /// <summary>收费流水的可选车牌颜色枚举码。</summary>
    /// <value>可为空；颜色码必须来自业务字典，不能推断 0 的含义。</value>
    public string? ColorCode { get; init; }
}

/// <summary>
/// 归一化后的 API 分页响应，保留原始 JSON 行以避免过早固定大表字段集。
/// </summary>
public sealed class TrafficApiPage
{
    /// <summary>当前页 JSON 行数据。</summary>
    /// <value>空结果为零元素集合。</value>
    public IReadOnlyList<JsonElement> Rows { get; init; } = Array.Empty<JsonElement>();

    /// <summary>API 返回的总记录数或封顶计数。</summary>
    /// <value>当 API 未返回 total 时为 0。</value>
    public long Total { get; init; }

    /// <summary>API 业务状态码。</summary>
    /// <value>成功为 200。</value>
    public int Code { get; init; } = 200;

    /// <summary>API 提供的响应消息。</summary>
    /// <value>可能为空。</value>
    public string? Message { get; init; }

    /// <summary>当前游标是否还有后续数据。</summary>
    /// <value>旧分页接口未返回此字段时为 false。</value>
    public bool HasMore { get; init; }

    /// <summary>Elasticsearch PIT ID。</summary>
    /// <value>只有 API V3 显式保留 PIT 时返回。</value>
    public string? PitId { get; init; }

    /// <summary>下一页 search_after 排序值。</summary>
    /// <value>只有深分页响应才返回。</value>
    public IReadOnlyList<JsonElement> SearchAfter { get; init; } = Array.Empty<JsonElement>();

    /// <summary>API 侧查询耗时毫秒数。</summary>
    /// <value>缺失时为 null。</value>
    public long? TookMs { get; init; }

    /// <summary>API 实际选择的数据源或查询引擎。</summary>
    /// <value>缺失时为 null。</value>
    public string? DataSource { get; init; }
}
