/*
 * @description 迁移 Java SysUpgradeInfoController 的租户升级记录查询、最新公告、维护与导出接口。
 * @author GPT-6
 * @date 2026-11-29 23:40:00
 */
using System.Globalization;
using System.Security.Claims;
using ClosedXML.Excel;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统升级信息 HTTP 入口，对应 Java /system/upgradeInfo。</summary>
[ApiController]
[Authorize]
[Route("/system/upgradeInfo")]
public sealed class SysUpgradeInfoController(ISysUpgradeInfoService service) : ControllerBase
{
    /// <summary>分页查询当前租户有效升级记录。</summary>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List([FromQuery] SysUpgradeInfoQuery query,
        [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        query.TenantId = GetTenantId();
        var page = await service.QueryAsync(query, pageNum, Math.Clamp(pageSize, 1, 200), cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>获取 Java Mapper 标记为最新版本的全局升级记录。</summary>
    [HttpGet("newest")]
    public async Task<ActionResult<AjaxResult>> Newest(CancellationToken cancellationToken)
    {
        var newest = await service.FindNewestAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(newest));
    }

    /// <summary>导出当前租户符合筛选条件的升级记录为 XLSX。</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] SysUpgradeInfoQuery query, CancellationToken cancellationToken)
    {
        query.TenantId = GetTenantId();
        var page = await service.QueryAsync(query, 1, 10_000, cancellationToken).ConfigureAwait(false);
        if (page.Total > 10_000) return BadRequest(AjaxResult.Error("升级记录导出最多支持10000条，请缩小筛选范围。"));
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("系统升级信息数据");
        var headers = new[] { "版本", "更新信息", "标记", "创建时间", "更新时间" };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        for (var i = 0; i < page.Rows.Count; i++)
        {
            var item = page.Rows[i];
            sheet.Cell(i + 2, 1).Value = item.Ver;
            sheet.Cell(i + 2, 2).Value = item.Info;
            sheet.Cell(i + 2, 3).Value = item.BackCol1;
            sheet.Cell(i + 2, 4).Value = item.CreateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            sheet.Cell(i + 2, 5).Value = item.UpdateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns(1, headers.Length).AdjustToContents();
        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "系统升级信息数据.xlsx");
    }

    /// <summary>读取当前租户升级记录详情；不返回其他租户的同 ID 记录。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken)
    {
        var item = await service.FindByIdAsync(id, GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增升级记录；用户、单位和租户审计字段全部取自当前会话。</summary>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysUpgradeInfo item, CancellationToken cancellationToken)
    {
        var saved = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(saved ? AjaxResult.Success("操作成功！", item.Id) : AjaxResult.Error());
    }

    /// <summary>更新当前租户升级记录的版本、说明和最新标记字段。</summary>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysUpgradeInfo item, CancellationToken cancellationToken)
    {
        var saved = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(saved ? AjaxResult.Success("操作成功！", item.Id) : AjaxResult.Error("升级记录不存在或不属于当前租户。"));
    }

    /// <summary>批量软删除当前租户自己的升级记录。</summary>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken)
    {
        var values = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length == 0 || values.Any(value => value.Length > 64))
            return Ok(AjaxResult.Error("升级记录 ID 不能为空或格式无效。"));
        var deleted = await service.DeleteAsync(values, GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(deleted));
    }

    private long GetUserId() => ParseRequiredClaim(ClaimTypes.NameIdentifier, "登录会话缺少有效 userId。");
    private long GetTenantId() => ParseRequiredClaim("ruoyi:tenant_id", "登录会话缺少有效 tenantId。");
    private long? GetEpsId()
    {
        var value = User.FindFirst("ruoyi:eps_id")?.Value;
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    }
    private long ParseRequiredClaim(string claimType, string message)
    {
        var value = User.FindFirst(claimType)?.Value;
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            throw new UnauthorizedAccessException(message);
        return id;
    }
}
