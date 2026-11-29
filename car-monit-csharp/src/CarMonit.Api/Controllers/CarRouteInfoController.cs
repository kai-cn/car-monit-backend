/*
 * @description 提供 Java /manager/routeinfo 对应的常用路线主档 CRUD 和 XLSX 导出接口。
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

/// <summary>常用路线管理接口；只维护管理库 car_route_info 快照。</summary>
/// <param name="service">常用路线应用服务。</param>
/// <param name="excelService">原始 EasyPOI XLSX 模板导出服务。</param>
[ApiController]
[Route("/manager/routeinfo")]
public sealed class CarRouteInfoController(
    ICarRouteInfoService service,
    ICarRouteInfoExcelService excelService) : ControllerBase
{
    /// <summary>分页查询有效常用路线。</summary>
    [Authorize(Policy = "perm:manager:routeinfo:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarRouteInfoQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>按条件导出 Java 原始 carRouterInfo.xlsx 模板。</summary>
    [Authorize(Policy = "perm:manager:routeinfo:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] CarRouteInfoQuery query,
        CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            file.FileName);
    }

    /// <summary>按主键读取路线详情；与 Java Mapper selectById 一致，不过滤软删除行。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增常用路线。</summary>
    [Authorize(Policy = "perm:manager:routeinfo:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarRouteInfo item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改常用路线。</summary>
    [Authorize(Policy = "perm:manager:routeinfo:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarRouteInfo item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改常用路线必须提供记录 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除常用路线。</summary>
    [Authorize(Policy = "perm:manager:routeinfo:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("常用路线 ID 不能为空或格式无效。"));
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
