/*
 * @description 定义 backend 大屏统计和实时预警对 car-monit-api V3 的只读访问边界。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Application.Traffic;

/// <summary>访问 API 侧大屏预聚合统计与 ES 实时预警列表。</summary>
public interface IBigScreenV3ApiClient
{
    /// <summary>查询逃费类型统计。</summary>
    /// <param name="startDate">开始日期；为空时 API 默认最近 7 天。</param>
    /// <param name="endDate">结束日期；为空时 API 默认今天。</param>
    /// <param name="orgId">管理机构 ID；API 支持精确筛选。</param>
    /// <param name="escapedType">逃费类型字典码。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>逃费类型车辆数和金额统计。</returns>
    /// <exception cref="ArgumentException">日期窗超过 7 天或格式非法时抛出。</exception>
    /// <exception cref="TrafficApiException">API 调用失败时通过 Task 抛出。</exception>
    Task<IReadOnlyList<BigScreenEscapeStat>> GetEscapeStatisticsAsync(string? startDate = null, string? endDate = null, string? orgId = null, string? escapedType = null, CancellationToken cancellationToken = default);

    /// <summary>查询追缴汇总。当前 API 不支持机构范围，非空时会拒绝请求。</summary>
    /// <param name="startDate">开始日期。</param>
    /// <param name="endDate">结束日期。</param>
    /// <param name="orgId">不支持的机构 ID 筛选。</param>
    /// <param name="orgCode">不支持的机构编码筛选。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>追缴总数/金额与完成数/金额。</returns>
    /// <exception cref="ArgumentException">不支持机构筛选或日期不合法时抛出。</exception>
    Task<BigScreenAuditStat> GetAuditStatisticsAsync(string? startDate = null, string? endDate = null, string? orgId = null, string? orgCode = null, CancellationToken cancellationToken = default);

    /// <summary>查询机构堵漏增收统计；当前 API 不支持机构/逃费类型过滤。</summary>
    /// <param name="queryDateType">统计口径 suo/zhan；默认 suo。</param>
    /// <param name="startDate">月份 yyyy-MM 或日期 yyyy-MM-dd。</param>
    /// <param name="applyTime1">可选开始日期。</param>
    /// <param name="applyTime2">可选结束日期。</param>
    /// <param name="orgId">不支持的机构 ID 筛选。</param>
    /// <param name="orgCode">不支持的机构编码筛选。</param>
    /// <param name="escapedType">不支持的逃费类型筛选。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>机构金额与车辆数量统计。</returns>
    Task<IReadOnlyList<BigScreenIncomeStat>> GetIncomeStatisticsAsync(string? queryDateType = null, string? startDate = null, string? applyTime1 = null, string? applyTime2 = null, string? orgId = null, string? orgCode = null, string? escapedType = null, CancellationToken cancellationToken = default);

    /// <summary>查询重点车辆通行预警 Top-N。</summary>
    /// <param name="startTime">开始日期；默认最近 7 天。</param>
    /// <param name="endTime">结束日期；默认今天。</param>
    /// <param name="topN">返回数量，最大 100。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>路段排名和数量列表。</returns>
    Task<IReadOnlyList<BigScreenWarningTop>> GetWarningTopAsync(string? startTime = null, string? endTime = null, int topN = 10, CancellationToken cancellationToken = default);

    /// <summary>查询实时车辆预警 ES 列表。</summary>
    /// <param name="query">路段、收费站、门架、服务区、车牌和抓拍类型筛选。</param>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>保留 API 原字段的 JSON 行。</returns>
    /// <exception cref="TrafficApiException">503 表示 ES 不可达；由调用方决定是否回退 Redis 快照。</exception>
    Task<IReadOnlyList<System.Text.Json.JsonElement>> GetWarningListAsync(BigScreenWarningQuery query, CancellationToken cancellationToken = default);
}
