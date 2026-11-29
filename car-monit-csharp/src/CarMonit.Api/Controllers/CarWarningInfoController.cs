using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Warnings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>预警车辆管理入口，对应 Java /manager/carwarning 路由。</summary>
/// <param name="service">预警车辆应用服务。</param>
/// <param name="excelService">基于原 Java carWarningInfo.xlsx 模板的导出服务。</param>
[ApiController]
[Route("/manager/carwarning")]
public sealed class CarWarningInfoController(ICarWarningInfoService service, ICarWarningInfoExcelService excelService) : ControllerBase
{
    /// <summary>按日期模式、路段和设施范围查询预警记录。</summary>
    /// <param name="query">兼容 Java CarWarningInfo 筛选字段；queryRante 保留前端历史拼写。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式；未显式设置权限注解，沿用 Host 已验证登录的 fallback policy。</returns>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarWarningInfoQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        PrepareQuery(query);
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>按 Java EasyPOI carWarningInfo.xlsx 模板导出筛选后的预警车辆记录。</summary>
    /// <param name="query">与预警列表一致的查询条件；默认仍查询当天在线记录。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>保留原模板 12 列顺序的 XLSX 下载附件。</returns>
    /// <remarks>最多导出 10000 条，超过限制时返回错误，避免无界全表加载到 API 内存。</remarks>
    [Authorize(Policy = "perm:manager:carwarning:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] CarWarningInfoQuery query, CancellationToken cancellationToken = default)
    {
        PrepareQuery(query);
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    /// <summary>按预警记录主键读取详情，并尝试补充历史轨迹中的服务区/收费站点位。</summary>
    /// <param name="id">预警记录主键。</param>
    /// <param name="cancellationToken">数据库和 Redis 操作取消信号。</param>
    /// <returns>AjaxResult.data 为预警详情；轨迹缓存缺失时 trailFwqList 为空数组。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增预警车辆记录。</summary>
    /// <param name="item">预警车辆业务字段。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为新预警记录 ID。</returns>
    [Authorize(Policy = "perm:manager:carwarning:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarWarningInfo item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改预警车辆记录。</summary>
    /// <param name="item">必须包含已有预警记录 ID。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为被修改的记录 ID。</returns>
    [Authorize(Policy = "perm:manager:carwarning:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarWarningInfo item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
            return BadRequest(AjaxResult.Error("修改预警记录必须提供记录 ID。"));
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除预警车辆记录。</summary>
    /// <param name="ids">逗号分隔的预警记录主键。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为实际受影响记录数。</returns>
    [Authorize(Policy = "perm:manager:carwarning:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0)
            return Ok(AjaxResult.Error("预警记录 ID 不能为空或格式无效。"));
        var count = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(count));
    }

    private static void PrepareQuery(CarWarningInfoQuery query)
    {
        var flag = string.IsNullOrWhiteSpace(query.QueryRante) ? "curDate" : query.QueryRante.Trim();
        query.Flag = flag;
        if (flag is "curDate" or "histhory")
            query.FlagTime = ChinaDateKey();

        // Preserve the Java "all" sentinel: it means no sectionCodeList predicate.
        var section = (query.SectionCode ?? "").Trim().TrimEnd(',');
        if (section.Length > 0)
        {
            if (!section.Contains("all", StringComparison.Ordinal))
                query.SectionCodeList = SplitCodes(section);
            query.SectionCode = null;
        }

        var codes = (query.Code ?? "").Trim().TrimEnd(',');
        if (codes.Length > 0)
        {
            query.CodeList = SplitCodes(codes);
            query.Code = null;
        }
        else if (string.IsNullOrWhiteSpace(query.Type) == false)
        {
            var capture = query.Type switch
            {
                "1" => "StationCapture",
                "2" => "GantryCapture",
                "3" => "ServiceAreaCapture",
                _ => ""
            };
            if (capture.Length > 0) query.CodeList = [capture];
        }
    }

    private static IReadOnlyList<string> SplitCodes(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();

    private static long GetUserId(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }

    private long GetUserId() => GetUserId(User);
    private long? GetEpsId() =>
        long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, out var id) ? id : null;
    private long? GetTenantId() =>
        long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, out var id) ? id : null;

    private static string ChinaDateKey()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }
}
