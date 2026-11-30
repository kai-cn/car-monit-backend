/*
 * @description 迁移 Java SysOperlogController 的操作日志列表、导出、删除和清空接口。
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

/// <summary>操作日志记录管理控制器。</summary>
/// <param name="service">操作日志查询与清理服务。</param>
[ApiController]
[Authorize]
[Route("/monitor/operlog")]
public sealed class SysOperlogController(ISysMonitorLogService service) : ControllerBase
{
    /// <summary>分页查询操作日志。</summary>
    /// <param name="query">标题、业务类型、状态、账号和日期筛选。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">每页数量。</param>
    /// <param name="cancellationToken">查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:monitor:operlog:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysOperLogQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= ReadDate("params.beginTime");
        query.EndTime ??= ReadDate("params.endTime");
        var page = await service.QueryOperLogAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>导出操作日志 XLSX，最大 5000 条。</summary>
    /// <param name="query">操作日志筛选条件。</param>
    /// <param name="cancellationToken">查询取消信号。</param>
    /// <returns>操作日志 XLSX 文件。</returns>
    [Authorize(Policy = "perm:monitor:operlog:export")]
    [OperLog("操作日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Export, SaveRequestData = false)]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysOperLogQuery query,
        CancellationToken cancellationToken)
    {
        query.BeginTime ??= ReadDate("params.beginTime");
        query.EndTime ??= ReadDate("params.endTime");
        var page = await service.QueryOperLogForExportAsync(query, cancellationToken).ConfigureAwait(false);
        if (page.Total > 5000)
            return BadRequest(AjaxResult.Error("操作日志导出最多支持5000条，请缩小筛选范围。"));

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("操作日志");
        var headers = new[] { "操作序号", "操作模块", "业务类型", "请求方法", "请求方式", "操作类别", "操作人员",
            "部门名称", "请求地址", "操作地址", "操作地点", "请求参数", "返回参数", "状态", "错误消息", "操作时间" };
        for (var index = 0; index < headers.Length; index++) sheet.Cell(1, index + 1).Value = headers[index];
        for (var index = 0; index < page.Rows.Count; index++)
        {
            var row = page.Rows[index];
            sheet.Cell(index + 2, 1).Value = row.OperId;
            sheet.Cell(index + 2, 2).Value = row.Title;
            sheet.Cell(index + 2, 3).Value = row.BusinessType;
            sheet.Cell(index + 2, 4).Value = row.Method;
            sheet.Cell(index + 2, 5).Value = row.RequestMethod;
            sheet.Cell(index + 2, 6).Value = row.OperatorType;
            sheet.Cell(index + 2, 7).Value = row.OperName;
            sheet.Cell(index + 2, 8).Value = row.DeptName;
            sheet.Cell(index + 2, 9).Value = row.OperUrl;
            sheet.Cell(index + 2, 10).Value = row.OperIp;
            sheet.Cell(index + 2, 11).Value = row.OperLocation;
            sheet.Cell(index + 2, 12).Value = row.OperParam;
            sheet.Cell(index + 2, 13).Value = row.JsonResult;
            sheet.Cell(index + 2, 14).Value = row.Status;
            sheet.Cell(index + 2, 15).Value = row.ErrorMsg;
            sheet.Cell(index + 2, 16).Value = row.OperTime;
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "操作日志.xlsx");
    }

    /// <summary>按 operIds 批量删除操作日志。</summary>
    /// <param name="operIds">逗号分隔的正整数主键。</param>
    /// <param name="cancellationToken">删除取消信号。</param>
    /// <returns>AjaxResult 删除数量。</returns>
    [Authorize(Policy = "perm:monitor:operlog:remove")]
    [OperLog("操作日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Delete)]
    [HttpDelete("{operIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string operIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(operIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("操作日志 ID 无效。"));
        var deleted = await service.DeleteOperLogAsync(ids, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(deleted));
    }

    /// <summary>清空操作日志表，与 Java TRUNCATE 语义一致。</summary>
    /// <param name="cancellationToken">清理取消信号。</param>
    /// <returns>AjaxResult 成功。</returns>
    [Authorize(Policy = "perm:monitor:operlog:remove")]
    [OperLog("操作日志", CarMonit.Domain.Monitoring.OperLogBusinessType.Clean, SaveRequestData = false)]
    [HttpDelete("clean")]
    public async Task<ActionResult<AjaxResult>> Clean(CancellationToken cancellationToken)
    {
        await service.CleanOperLogAsync(cancellationToken).ConfigureAwait(false);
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
