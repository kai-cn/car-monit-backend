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
    ICarSuspiciousService suspicious,
    IBigScreenDictionaryService dictionaries,
    ICarInfoSnapshotReader carInfoSnapshot) : ControllerBase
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

    /// <summary>获取路线/路段选择项，首项固定为全部。</summary>
    /// <param name="cancellationToken">维表 API 查询取消信号。</param>
    /// <returns>SectionVO 风格字段：roadCode、roadName、sectionCode、sectionName。</returns>
    [HttpGet("sectionList")]
    public async Task<ActionResult<AjaxResult>> SectionList(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(AjaxResult.Success(await dictionaries.GetSectionListAsync(cancellationToken).ConfigureAwait(false)));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
    }

    /// <summary>根据收费站/门架/服务区类型和已选路段编码读取设备维表。</summary>
    /// <param name="type">1 收费站、2 门架、3 服务区。</param>
    /// <param name="sectionCodeList">可选逗号分隔路段编码；section_all 表示全部路段。</param>
    /// <param name="cancellationToken">维表 API 查询取消信号。</param>
    /// <returns>TollGantryFwqVO 风格设备列表。</returns>
    [HttpGet("tollGantryFwqList")]
    public async Task<ActionResult<AjaxResult>> TollGantryFwqList(
        [FromQuery] int type,
        [FromQuery] string? sectionCodeList,
        CancellationToken cancellationToken)
    {
        try
        {
            var rows = await dictionaries.GetDeviceListAsync(type, sectionCodeList, cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
    }

    /// <summary>获取当前用户可见的管理中心/组织维表。</summary>
    /// <param name="cancellationToken">维表 API 查询取消信号。</param>
    /// <returns>OrgVO 风格组织列表。</returns>
    /// <remarks>非全局管理员必须有服务端签发的 ruoyi:org_code claim；不接受请求体自行扩展组织范围。</remarks>
    [HttpGet("orgList")]
    public async Task<ActionResult<AjaxResult>> OrgList(CancellationToken cancellationToken)
    {
        var globalAdmin = User.FindAll("ruoyi:permission")
            .Any(claim => claim.Value == "*:*:*");
        var orgCode = User.FindFirst("ruoyi:org_code")?.Value;
        if (!globalAdmin && string.IsNullOrWhiteSpace(orgCode))
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                AjaxResult.Error(403, "当前登录会话没有经过服务端验证的组织范围，拒绝查询组织列表。"));
        }

        try
        {
            var rows = await dictionaries.GetOrganizationListAsync(
                globalAdmin ? null : orgCode, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(rows));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
    }

    /// <summary>获取当前 Redis car_list 中的重点车辆卡片数据。</summary>
    /// <param name="cancellationToken">Redis 快照读取取消信号。</param>
    /// <returns>当前有效重点车辆档案；Redis 不可用时不伪造空列表。</returns>
    [HttpGet("carVoList")]
    public async Task<ActionResult<AjaxResult>> CarVoList(CancellationToken cancellationToken)
    {
        try
        {
            var rows = await carInfoSnapshot.GetCarListAsync(cancellationToken).ConfigureAwait(false);
            if (rows is null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    AjaxResult.Error(503, "Redis car_list 快照不存在；请检查重点车辆快照刷新任务。"));
            }

            return Ok(AjaxResult.Success(rows.Where(row => row.Status == "1").ToArray()));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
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
