/*
 * @description 提供可疑车辆候选列表、详情、历史归档和主档维护 API。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>可疑车辆主档管理；人工核实事务和轨迹同步任务由独立工作流负责。</summary>
/// <param name="service">可疑车辆主档应用服务。</param>
/// <param name="reviewService">可疑车辆人工核实原子事务与提交后缓存刷新服务。</param>
[ApiController]
[Route("/manager/suspicious")]
public sealed class CarSuspiciousController(ICarSuspiciousService service, ICarSuspiciousReviewService reviewService) : ControllerBase
{
    /// <summary>分页查询当前可疑车辆。</summary>
    [Authorize(Policy = "perm:manager:suspicious:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarSuspiciousQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按车牌查询可疑车辆；空车牌返回空集，不允许退化为全表检索。</summary>
    [HttpGet("listCarNo")]
    public async Task<ActionResult<TableDataInfo>> ListCarNo(
        [FromQuery] CarSuspiciousQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryByPlatePageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>查询全部筛选条件下的可疑车辆分页结果。</summary>
    [HttpGet("listAll")]
    public async Task<ActionResult<TableDataInfo>> ListAll(
        [FromQuery] CarSuspiciousQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按车牌查询已确认逃费车辆并汇总人工核实金额。</summary>
    [HttpGet("listFileCarNo")]
    public async Task<ActionResult<TableDataInfo>> ListFileCarNo(
        [FromQuery] CarSuspiciousQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.IsExcept = "1";
        query.CheckStatus = "1";
        var page = await service.QueryByPlatePageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var details = new List<CarSuspicious>(page.Rows.Count);
        foreach (var row in page.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var detail = await service.FindByIdAsync(row.Id!, cancellationToken).ConfigureAwait(false) ?? row;
            var checks = detail.CheckList ?? Array.Empty<CarSuspiciousCheck>();
            detail.ChargeAmount = checks.Sum(item => item.ChargeAmount ?? 0m).ToString("0.00", CultureInfo.InvariantCulture);
            detail.TotalAmount = checks.Sum(item => item.TotalAmount ?? 0m).ToString("0.00", CultureInfo.InvariantCulture);
            detail.DifAmount = checks.Sum(item => item.DifAmount ?? 0m).ToString("0.00", CultureInfo.InvariantCulture);
            details.Add(detail);
        }

        return Ok(TableDataInfo.From(details, page.Total));
    }

    /// <summary>分页查询历史归档表 car_suspicious_back。</summary>
    [HttpGet("listHistory")]
    public async Task<ActionResult<TableDataInfo>> ListHistory(
        [FromQuery] CarSuspiciousQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryHistoryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按主键读取当前可疑车辆详情，并加载人工核实子表；不执行地图 geometry 重建。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>按主键读取可疑车辆历史归档详情。</summary>
    [HttpGet("history/{id}")]
    public async Task<ActionResult<AjaxResult>> GetHistoryInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindHistoryByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增可疑车辆候选记录；创建人和单位字段来自认证会话。</summary>
    [Authorize(Policy = "perm:manager:suspicious:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarSuspicious item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改可疑车辆候选主档。</summary>
    [Authorize(Policy = "perm:manager:suspicious:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarSuspicious item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改可疑车辆必须提供记录 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除可疑车辆主档；不会删除历史归档或人工核实明细。</summary>
    [Authorize(Policy = "perm:manager:suspicious:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("可疑车辆 ID 不能为空或格式无效。"));
        }

        var count = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(count));
    }

    /// <summary>人工核实可疑车辆；主表、核实子表和异常追缴流水在一个事务中提交。</summary>
    [Authorize(Policy = "perm:manager:suspicious:check")]
    [HttpPut("check")]
    public async Task<ActionResult<AjaxResult>> Check(
        [FromBody] CarSuspicious request,
        CancellationToken cancellationToken = default)
    {
        var outcome = await reviewService.ReviewAsync(
            request, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        if (!outcome.Success)
        {
            return Ok(AjaxResult.Error(outcome.Message));
        }

        var message = outcome.CacheRefreshed
            ? outcome.Message
            : outcome.Message + "车辆档案缓存刷新失败，请检查 Redis；数据库核实已提交，无需重复提交。";
        return Ok(AjaxResult.Success(message, outcome.SuspiciousId));
    }

    private long GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }

    private long? GetEpsId() =>
        long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value : null;

    private long? GetTenantId() =>
        long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value : null;
}
