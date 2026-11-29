/*
 * @description 提供 Java /manager/splitrecord 对应的拆分流水管理 CRUD 与 XLSX 导出接口。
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

/// <summary>拆分流水管理接口，只操作后台 car_split_record 管理表。</summary>
/// <param name="service">拆分流水应用服务。</param>
/// <param name="excelService">Java 原始 EasyPOI XLSX 模板导出服务。</param>
[ApiController]
[Route("/manager/splitrecord")]
public sealed class CarSplitRecordController(
    ICarSplitRecordService service,
    ICarSplitRecordExcelService excelService) : ControllerBase
{
    /// <summary>分页查询有效拆分流水记录。</summary>
    [Authorize(Policy = "perm:manager:splitrecord:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarSplitRecordQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>按原始 carSplitRecord.xlsx 模板导出筛选记录。</summary>
    [Authorize(Policy = "perm:manager:splitrecord:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] CarSplitRecordQuery query, CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            file.FileName);
    }

    /// <summary>读取拆分流水详情；与 Java Mapper selectById 一致，不额外过滤软删除记录。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增拆分流水记录。</summary>
    [Authorize(Policy = "perm:manager:splitrecord:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarSplitRecord item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改拆分流水记录。</summary>
    [Authorize(Policy = "perm:manager:splitrecord:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarSplitRecord item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改拆分流水必须提供记录 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除拆分流水记录。</summary>
    [Authorize(Policy = "perm:manager:splitrecord:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("拆分流水 ID 不能为空或格式无效。"));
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
