/*
 * @description 迁移 Java /manager/cartrackinfo 的管理 CRUD 与 API-first 历史轨迹查询。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Traffic;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>车辆轨迹管理和在线历史轨迹查询。</summary>
/// <param name="service">管理库 car_track_info CRUD 服务。</param>
/// <param name="excelService">管理记录 Excel 导出服务。</param>
/// <param name="trafficClient">car-monit-api 轨迹查询客户端。</param>
[ApiController]
[Route("/manager/cartrackinfo")]
public sealed class CarTrackInfoController(
    ICarTrackInfoService service,
    ICarTrackInfoExcelService excelService,
    ITrafficDataApiClient trafficClient) : ControllerBase
{
    /// <summary>分页查询后台 car_track_info 元数据，不读取轨迹事实表。</summary>
    [Authorize(Policy = "perm:manager:cartrackinfo:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarTrackInfoQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按车牌查询历史轨迹；数据由 API 侧 ES 元数据和 GaussDB 轨迹点组合返回。</summary>
    [HttpGet("listByCarId")]
    public async Task<ActionResult<TableDataInfo>> ListByCarId(
        [FromQuery] CarTrackHistoryQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeHistoryQuery(query);
        var result = await trafficClient.QueryAsync(
            TrafficDataTable.Trail, ToApiQuery(normalized, pageNum, pageSize), cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>在给定时间范围内查询轨迹；API 索引要求车牌，无车牌时不读取已停用的本地物化表。</summary>
    [HttpGet("listByCarByTime")]
    public async Task<ActionResult<TableDataInfo>> ListByCarByTime(
        [FromQuery] CarTrackHistoryQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.CarNo))
        {
            return BadRequest(AjaxResult.Error(
                "当前轨迹查询 API 必须提供车牌号；不再从已停用的本地 zdata_trail_tracks 物化表回退。"));
        }

        var normalized = NormalizeHistoryQuery(query);
        var result = await trafficClient.QueryAsync(
            TrafficDataTable.Trail, ToApiQuery(normalized, pageNum, pageSize), cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按管理记录 ID 读取详情，含可选轨迹 JSON 快照。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>导出 car_track_info 管理记录。</summary>
    [Authorize(Policy = "perm:manager:cartrackinfo:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] CarTrackInfoQuery query, CancellationToken cancellationToken = default)
    {
        var result = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(result.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            result.FileName);
    }

    /// <summary>新增管理轨迹记录。</summary>
    [Authorize(Policy = "perm:manager:cartrackinfo:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarTrackInfo item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改管理轨迹记录。</summary>
    [Authorize(Policy = "perm:manager:cartrackinfo:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarTrackInfo item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改轨迹管理记录必须提供记录 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除管理轨迹记录。</summary>
    [Authorize(Policy = "perm:manager:cartrackinfo:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("轨迹管理记录 ID 不能为空或格式无效。"));
        }

        var count = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(count));
    }

    private static CarTrackHistoryQuery NormalizeHistoryQuery(CarTrackHistoryQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }

        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone);
        return query with
        {
            ApplyTime1 = string.IsNullOrWhiteSpace(query.ApplyTime1)
                ? now.AddDays(-365).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : query.ApplyTime1.Trim(),
            ApplyTime2 = string.IsNullOrWhiteSpace(query.ApplyTime2)
                ? now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : query.ApplyTime2.Trim()
        };
    }

    private static TrafficDataQuery ToApiQuery(CarTrackHistoryQuery query, int pageNum, int pageSize) => new()
    {
        StartTime = query.ApplyTime1!,
        EndTime = query.ApplyTime2!,
        PlateNumber = query.CarNo,
        PageNum = Math.Max(1, pageNum),
        PageSize = Math.Clamp(pageSize, 1, 100),
        NeedTotal = true
    };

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
