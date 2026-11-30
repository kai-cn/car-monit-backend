/*
 * @description 迁移 Java BigScreenController 的统计、地图点位和实时预警可用端点。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Traffic;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>管理大屏查询控制器；事实流水查询仍由 car-monit-api 负责。</summary>
/// <param name="data">API-first 大屏统计/预警查询服务。</param>
/// <param name="locations">Java car_list 快照地图点位计算服务。</param>
/// <param name="suspicious">可疑车辆候选记录查询服务。</param>
[ApiController]
[Authorize]
[Route("/manager/bigScreen")]
public sealed class BigScreenController(
    BigScreenDataService data,
    BigScreenCarLocationService locations,
    ICarSuspiciousService suspicious) : ControllerBase
{
    /// <summary>获取大屏逃费类型和金额统计。</summary>
    /// <param name="query">日期、机构和逃费类型参数。</param>
    /// <param name="cancellationToken">API 查询取消信号。</param>
    /// <returns>逃费类型统计数组。</returns>
    /// <exception cref="ArgumentException">API 当前不支持 orgCode 范围时拒绝请求。</exception>
    [HttpGet("carStatistics")]
    public async Task<ActionResult<AjaxResult>> CarStatistics(
        [FromQuery] IncomeStatisticParam query,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(query.OrgCode))
            return BadRequest(AjaxResult.Error("当前大屏 V3 escape 统计只支持 orgId，不支持 orgCode；已拒绝未过滤的全域查询。"));

        try
        {
            var rows = await data.GetEscapeStatisticsAsync(
                BuildCacheScope(),
                ResolveStartDate(query),
                ResolveEndDate(query),
                query.OrgId,
                query.EscapedType,
                cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>获取车辆逃费追缴总量和完成金额统计。</summary>
    /// <param name="query">统计日期和可选机构范围。</param>
    /// <param name="cancellationToken">API 查询取消信号。</param>
    /// <returns>追缴统计对象。</returns>
    [HttpGet("carAudit")]
    public async Task<ActionResult<AjaxResult>> CarAudit(
        [FromQuery] IncomeStatisticParam query,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await data.GetAuditStatisticsAsync(
                BuildCacheScope(),
                ResolveStartDate(query),
                ResolveEndDate(query),
                query.OrgId,
                query.OrgCode,
                cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(result));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>获取机构堵漏增收统计，默认按管理所统计。</summary>
    /// <param name="query">统计口径、月份、时间范围和机构条件。</param>
    /// <param name="cancellationToken">API 查询取消信号。</param>
    /// <returns>机构名称、补缴金额和车辆数列表。</returns>
    [HttpGet("incomeStatistic")]
    public async Task<ActionResult<AjaxResult>> IncomeStatistic(
        [FromQuery] IncomeStatisticParam query,
        CancellationToken cancellationToken)
    {
        try
        {
            var rows = await data.GetIncomeStatisticsAsync(
                BuildCacheScope(),
                query.QueryDateType,
                ResolveStartDate(query),
                query.ApplyTime1,
                query.ApplyTime2,
                query.OrgId,
                query.OrgCode,
                query.EscapedType,
                cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>获取路段预警车辆数 Top-N，API 时间范围上限为最近 7 天。</summary>
    /// <param name="startTime">开始日期。</param>
    /// <param name="endTime">结束日期。</param>
    /// <param name="topN">返回数量，最大 100。</param>
    /// <param name="cancellationToken">API 查询取消信号。</param>
    /// <returns>路段排名列表。</returns>
    [HttpGet("topTen")]
    public async Task<ActionResult<AjaxResult>> TopTen(
        [FromQuery] string? startTime,
        [FromQuery] string? endTime,
        [FromQuery] int topN = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var rows = await data.GetWarningTopAsync(
                BuildCacheScope(), startTime, endTime, topN, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>获取重点车辆 Redis 快照地图点位。</summary>
    /// <param name="query">路线/路段/收费站/门架/服务区/逃费类型/车牌条件。</param>
    /// <param name="cancellationToken">Redis 快照读取取消信号。</param>
    /// <returns>经纬度点位数组；Redis 快照不存在时返回 503。</returns>
    [HttpGet("carLocation")]
    public async Task<ActionResult<AjaxResult>> CarLocation(
        [FromQuery] CarLocationParam query,
        CancellationToken cancellationToken)
    {
        try
        {
            var rows = await locations.QueryAsync(query, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
    }

    /// <summary>获取实时车辆预警列表；API ES 不可用时由两级缓存按 stale TTL 降级。</summary>
    /// <param name="query">地图同款过滤参数。</param>
    /// <param name="cancellationToken">API/缓存查询取消信号。</param>
    /// <returns>API 保留字段的 JSON 行数组。</returns>
    [HttpGet("carWarning")]
    public async Task<ActionResult<AjaxResult>> CarWarning(
        [FromQuery] CarLocationParam query,
        CancellationToken cancellationToken)
    {
        try
        {
            var normalized = BigScreenLocationQueryNormalizer.Normalize(query);
            var rows = await data.GetWarningListAsync(
                BuildCacheScope(), normalized, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>获取人工核实候选可疑车辆 Top 10。</summary>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>可疑车辆列表。</returns>
    [HttpGet("exceptionCar")]
    public async Task<ActionResult<AjaxResult>> ExceptionCar(CancellationToken cancellationToken)
    {
        var rows = await suspicious.QueryTop10Async(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    private string BuildCacheScope()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "unknown-user";
        var tenant = User.FindFirst("ruoyi:tenant_id")?.Value ?? "no-tenant";
        var department = User.FindFirst("ruoyi:dept_id")?.Value ?? "no-dept";
        return $"{tenant}|{department}|{userId}";
    }

    private static string? ResolveStartDate(IncomeStatisticParam query) =>
        !string.IsNullOrWhiteSpace(query.ApplyTime1) ? query.ApplyTime1 :
        !string.IsNullOrWhiteSpace(query.StartDate) ? query.StartDate :
        !string.IsNullOrWhiteSpace(query.Year) && !string.IsNullOrWhiteSpace(query.Month)
            ? $"{query.Year}-{query.Month}-01"
            : null;

    private static string? ResolveEndDate(IncomeStatisticParam query) =>
        !string.IsNullOrWhiteSpace(query.ApplyTime2) ? query.ApplyTime2 :
        !string.IsNullOrWhiteSpace(query.Year) && !string.IsNullOrWhiteSpace(query.Month) &&
        DateTime.TryParseExact($"{query.Year}-{query.Month}-01", "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var start)
            ? start.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture)
            : null;
}
