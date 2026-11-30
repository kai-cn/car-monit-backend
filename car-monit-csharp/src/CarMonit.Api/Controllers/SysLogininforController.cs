/*
 * @description 迁移 Java SysLogininforController 的登录日志列表、导出、删除和清空接口。
 * @author GPT-6
 * @date 2026-11-30
 */
using ClosedXML.Excel;
using CarMonit.Api.Filters;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统访问记录管理控制器。</summary>
/// <param name="service">登录日志查询与清理服务。</param>
[ApiController]
[Authorize]
[Route("/monitor/logininfor")]
public sealed class SysLogininforController(ISysMonitorLogService service) : ControllerBase
{
    /// <summary>分页查询登录日志。</summary>
    /// <param name="query">账号、IP、状态和日期范围。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">每页数量。</param>
    /// <param name="cancellationToken">查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:monitor:logininfor:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysLogininforQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= ReadDate("params.beginTime");
        query.EndTime ??= ReadDate("params.endTime");
        var page = await service.QueryLogininforAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>导出筛选结果为 XLSX，最大 5000 条，避免无界加载审计数据。</summary>
    /// <param name="query">登录日志筛选条件。</param>
    /// <param name="cancellationToken">查询取消信号。</param>
    /// <returns>登录日志 XLSX 文件。</returns>
    [Authorize(Policy = "perm:monitor:logininfor:export")]
    [OperLog("登录日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Export, SaveRequestData = false)]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysLogininforQuery query,
        CancellationToken cancellationToken)
    {
        query.BeginTime ??= ReadDate("params.beginTime");
        query.EndTime ??= ReadDate("params.endTime");
        var page = await service.QueryLogininforForExportAsync(query, cancellationToken).ConfigureAwait(false);
        if (page.Total > 5000)
            return BadRequest(AjaxResult.Error("登录日志导出最多支持5000条，请缩小筛选范围。"));

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("登录日志");
        var headers = new[] { "序号", "用户账号", "登录状态", "登录地址", "登录地点", "浏览器", "操作系统", "提示消息", "访问时间" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(1, index + 1).Value = headers[index];
        for (var index = 0; index < page.Rows.Count; index++)
        {
            var row = page.Rows[index];
            sheet.Cell(index + 2, 1).Value = row.InfoId;
            sheet.Cell(index + 2, 2).Value = row.UserName;
            sheet.Cell(index + 2, 3).Value = row.Status;
            sheet.Cell(index + 2, 4).Value = row.Ipaddr;
            sheet.Cell(index + 2, 5).Value = row.LoginLocation;
            sheet.Cell(index + 2, 6).Value = row.Browser;
            sheet.Cell(index + 2, 7).Value = row.Os;
            sheet.Cell(index + 2, 8).Value = row.Msg;
            sheet.Cell(index + 2, 9).Value = row.LoginTime;
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "登录日志.xlsx");
    }

    /// <summary>按 infoIds 批量删除登录记录。</summary>
    /// <param name="infoIds">逗号分隔的正整数主键。</param>
    /// <param name="cancellationToken">删除取消信号。</param>
    /// <returns>AjaxResult 删除数量。</returns>
    [Authorize(Policy = "perm:monitor:logininfor:remove")]
    [OperLog("登录日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Delete)]
    [HttpDelete("{infoIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string infoIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(infoIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("登录日志 ID 无效。"));
        var deleted = await service.DeleteLogininforAsync(ids, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(deleted));
    }

    /// <summary>清空登录日志表，与 Java TRUNCATE 语义一致。</summary>
    /// <param name="cancellationToken">清理取消信号。</param>
    /// <returns>AjaxResult 成功。</returns>
    [Authorize(Policy = "perm:monitor:logininfor:remove")]
    [OperLog("登录日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Clean, SaveRequestData = false)]
    [HttpDelete("clean")]
    public async Task<ActionResult<AjaxResult>> Clean(CancellationToken cancellationToken)
    {
        await service.CleanLogininforAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success());
    }

    private DateTime? ReadDate(string name) =>
        DateTime.TryParse(Request.Query[name], System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeLocal, out var value) ? value : null;

    private static IReadOnlyList<long> ParseIds(string value)
    {
        var ids = new List<long>();
        foreach (var item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(item, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            ids.Add(id);
        }
        return ids.Count == 0 || ids.Count > 500 ? [] : ids.Distinct().Count() == ids.Count ? ids : [];
    }
}
