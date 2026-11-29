/*
 * @description 提供 Java /manager/suspiciouscheck 对应的人工核实明细 CRUD。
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

/// <summary>可疑车辆人工核实明细管理。</summary>
/// <param name="service">人工核实明细应用服务。</param>
[ApiController]
[Route("/manager/suspiciouscheck")]
public sealed class CarSuspiciousCheckController(ICarSuspiciousCheckService service) : ControllerBase
{
    /// <summary>分页查询人工核实明细。</summary>
    [Authorize(Policy = "perm:manager:suspiciouscheck:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarSuspiciousCheckQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按主键读取人工核实明细。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增人工核实明细。</summary>
    [Authorize(Policy = "perm:manager:suspiciouscheck:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarSuspiciousCheck item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改人工核实明细。</summary>
    [Authorize(Policy = "perm:manager:suspiciouscheck:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarSuspiciousCheck item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改核实明细必须提供记录 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除人工核实明细。</summary>
    [Authorize(Policy = "perm:manager:suspiciouscheck:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("核实明细 ID 不能为空或格式无效。"));
        }

        var count = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(count));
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
