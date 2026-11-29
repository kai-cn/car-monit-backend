/*
 * @description 迁移 Java SysIndexMenuController 的候选菜单、我的收藏、导出和收藏维护接口。
 * @author GPT-6
 * @date 2026-11-29 23:25:00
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

/// <summary>用户常用菜单 HTTP 入口，对应 Java /system/indexmenu。</summary>
/// <param name="service">按当前用户身份执行菜单授权查询和收藏维护的服务。</param>
[ApiController]
[Authorize]
[Route("/system/indexmenu")]
public sealed class SysIndexMenuController(ISysIndexMenuService service) : ControllerBase
{
    /// <summary>分页读取当前用户有权访问但尚未收藏的可见页面叶子菜单。</summary>
    /// <param name="query">子菜单名和父菜单名包含筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页大小，最大 200。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 结构。</returns>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysIndexMenuQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var (userId, _, _) = GetCurrentUser();
        var page = await service.QueryCandidatesAsync(
            query, userId, pageNum, Math.Clamp(pageSize, 1, 200), cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>读取当前用户最近收藏的最多九个菜单和前端路由。</summary>
    [HttpGet("mylist")]
    public async Task<ActionResult<AjaxResult>> MyList(CancellationToken cancellationToken)
    {
        var (userId, _, _) = GetCurrentUser();
        var rows = await service.FindPinnedAsync(userId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>导出当前用户有权访问且尚未收藏的页面菜单为 XLSX。</summary>
    [Authorize(Policy = "perm:system:indexmenu:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysIndexMenuQuery query, CancellationToken cancellationToken)
    {
        var (userId, _, _) = GetCurrentUser();
        var page = await service.QueryCandidatesAsync(query, userId, 1, 10_000, cancellationToken)
            .ConfigureAwait(false);
        if (page.Total > 10_000)
            return BadRequest(AjaxResult.Error("常用菜单导出最多支持10000条，请缩小筛选范围。"));

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("用户常用菜单数据");
        sheet.Cell(1, 1).Value = "菜单ID";
        sheet.Cell(1, 2).Value = "上级菜单";
        sheet.Cell(1, 3).Value = "菜单名称";
        for (var i = 0; i < page.Rows.Count; i++)
        {
            var row = page.Rows[i];
            sheet.Cell(i + 2, 1).Value = row.MenuId ?? 0L;
            sheet.Cell(i + 2, 2).Value = row.MenuName2;
            sheet.Cell(i + 2, 3).Value = row.MenuName;
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns(1, 3).AdjustToContents();
        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "用户常用菜单数据.xlsx");
    }

    /// <summary>读取当前用户自己的收藏详情；即使传入其他用户 UUID 也不会返回他人的记录。</summary>
    [Authorize(Policy = "perm:system:indexmenu:query")]
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken)
    {
        var (userId, _, _) = GetCurrentUser();
        var item = await service.FindByIdAsync(id, userId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>批量替换当前用户常用菜单；菜单 ID 来自逗号分隔的请求字段。</summary>
    /// <param name="item">包含 menuIds 的请求对象，其他身份/审计字段不采信。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] SysIndexMenu item, CancellationToken cancellationToken)
    {
        try
        {
            var (userId, epsId, tenantId) = GetCurrentUser();
            var ids = ParseMenuIds(item.MenuIds);
            var inserted = await service.ReplacePinnedAsync(ids, userId, epsId, tenantId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(inserted));
        }
        catch (SysIndexMenuForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>新增或修改当前用户收藏记录；不能转移或覆盖其他用户收藏。</summary>
    [Authorize(Policy = "perm:system:indexmenu:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] SysIndexMenu item, CancellationToken cancellationToken)
    {
        try
        {
            var (userId, epsId, tenantId) = GetCurrentUser();
            var saved = await service.SaveAsync(item, userId, epsId, tenantId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(saved ? AjaxResult.Success("操作成功！", item.Id) : AjaxResult.Error("收藏记录不存在。"));
        }
        catch (SysIndexMenuForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>按 UUID 批量软删除当前用户自己的收藏记录。</summary>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken)
    {
        var values = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length == 0 || values.Any(value => value.Length > 64))
            return Ok(AjaxResult.Error("收藏记录 ID 不能为空或格式无效。"));
        var (userId, _, _) = GetCurrentUser();
        var deleted = await service.DeleteAsync(values, userId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(deleted));
    }

    private (long UserId, long? EpsId, long? TenantId) GetCurrentUser()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
            throw new UnauthorizedAccessException("登录会话缺少有效 userId。");
        var epsId = ParseNullableLong(User.FindFirst("ruoyi:eps_id")?.Value);
        var tenantId = ParseNullableLong(User.FindFirst("ruoyi:tenant_id")?.Value);
        return (userId, epsId, tenantId);
    }

    private static long? ParseNullableLong(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    private static IReadOnlyList<long> ParseMenuIds(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        var ids = new List<long>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                throw new ArgumentException("菜单 ID 格式无效。", nameof(value));
            ids.Add(id);
        }
        return ids.Distinct().ToArray();
    }
}
