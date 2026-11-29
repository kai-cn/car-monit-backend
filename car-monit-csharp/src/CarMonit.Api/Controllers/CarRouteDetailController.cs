using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>常用路线明细管理接口，对应 Java /manager/routedetail 路由。</summary>
/// <param name="service">路线明细应用服务。</param>
/// <param name="excelService">路线明细 XLSX 导出服务。</param>
[ApiController]
[Route("/manager/routedetail")]
public sealed class CarRouteDetailController(ICarRouteDetailService service, ICarRouteDetailExcelService excelService) : ControllerBase
{
    /// <summary>分页查询有效常用路线明细。</summary>
    [Authorize(Policy = "perm:manager:routedetail:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List([FromQuery] CarRouteDetailQuery query,
        [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>导出常用路线快照；不重新计算实时轨迹。</summary>
    [Authorize(Policy = "perm:manager:routedetail:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarRouteDetailQuery query, CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    /// <summary>按主键读取路线明细；与 Java Mapper 一致，不额外排除软删除行。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增常用路线明细。</summary>
    [Authorize(Policy = "perm:manager:routedetail:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarRouteDetail item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改常用路线明细。</summary>
    [Authorize(Policy = "perm:manager:routedetail:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarRouteDetail item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id)) return BadRequest(AjaxResult.Error("修改路线明细必须提供记录 ID。"));
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除路线明细。</summary>
    [Authorize(Policy = "perm:manager:routedetail:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0) return Ok(AjaxResult.Error("路线明细 ID 不能为空或格式无效。"));
        return Ok(AjaxResult.Success(await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false)));
    }

    private long GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }
    private long? GetEpsId() => long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, out var value) ? value : null;
    private long? GetTenantId() => long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, out var value) ? value : null;
}
