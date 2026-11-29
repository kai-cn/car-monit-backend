/*
 * @description 迁移 Java SysPostController 的岗位查询、CRUD、下拉和 XLSX 导出接口。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using System.Globalization;
using ClosedXML.Excel;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统岗位管理入口，对应 Java /system/post。</summary>
/// <param name="service">岗位查询、唯一性校验和用户分配保护服务。</param>
[ApiController]
[Route("/system/post")]
public sealed class SysPostController(ISysPostService service) : ControllerBase
{
    /// <summary>分页查询岗位列表，编码和名称使用包含匹配。</summary>
    /// <param name="query">岗位编码、名称和状态筛选条件。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">每页记录数，服务端最大为 200。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 结构。</returns>
    [Authorize(Policy = "perm:system:post:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysPostQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var page = await service.QueryAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>导出符合筛选条件的全部岗位为 Java 注解列对应的 XLSX 工作簿。</summary>
    /// <param name="query">岗位编码、名称和状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>包含 Java SysPost @Excel 五个字段的 XLSX 文件。</returns>
    [Authorize(Policy = "perm:system:post:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysPostQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAllAsync(query, cancellationToken).ConfigureAwait(false);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("岗位数据");
        var headers = new[] { "岗位序号", "岗位编码", "岗位名称", "岗位排序", "状态" };
        for (var column = 0; column < headers.Length; column++)
            sheet.Cell(1, column + 1).Value = headers[column];

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var excelRow = index + 2;
            sheet.Cell(excelRow, 1).Value = row.PostId ?? 0L;
            sheet.Cell(excelRow, 2).Value = row.PostCode;
            sheet.Cell(excelRow, 3).Value = row.PostName;
            sheet.Cell(excelRow, 4).Value = row.PostSort;
            sheet.Cell(excelRow, 5).Value = row.Status switch
            {
                "0" => "正常",
                "1" => "停用",
                _ => row.Status
            };
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns(1, headers.Length).AdjustToContents();
        await using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "岗位数据.xlsx");
    }

    /// <summary>按岗位 ID 查询详情。</summary>
    /// <param name="postId">岗位主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为岗位实体，不存在时与 Java 一样为空。</returns>
    [Authorize(Policy = "perm:system:post:query")]
    [HttpGet("{postId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long postId, CancellationToken cancellationToken)
    {
        var post = await service.FindByIdAsync(postId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(post));
    }

    /// <summary>新增岗位；名称和编码必须全表唯一。</summary>
    /// <param name="post">岗位编码、名称、排序及可选备注。</param>
    /// <param name="cancellationToken">MySQL 写入取消信号。</param>
    /// <returns>AjaxResult 业务成功/失败响应。</returns>
    [Authorize(Policy = "perm:system:post:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] SysPost post, CancellationToken cancellationToken)
    {
        post.CreateBy = User.Identity?.Name;
        try
        {
            await service.CreateAsync(post, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success());
        }
        catch (SysPostConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>修改岗位资料；主键必须存在，名称和编码仍需全表唯一。</summary>
    /// <param name="post">岗位主键及待更新字段。</param>
    /// <param name="cancellationToken">MySQL 写入取消信号。</param>
    /// <returns>AjaxResult 业务成功/失败响应。</returns>
    [Authorize(Policy = "perm:system:post:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] SysPost post, CancellationToken cancellationToken)
    {
        post.UpdateBy = User.Identity?.Name;
        try
        {
            var updated = await service.UpdateAsync(post, cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("岗位不存在。"));
        }
        catch (SysPostConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>批量删除岗位；任一岗位仍分配给用户时整批失败。</summary>
    /// <param name="postIds">逗号分隔的岗位主键。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [Authorize(Policy = "perm:system:post:remove")]
    [HttpDelete("{postIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(
        string postIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(postIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("岗位 ID 不能为空或格式无效。"));
        try
        {
            var deleted = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
            return Ok(deleted > 0 ? AjaxResult.Success() : AjaxResult.Error());
        }
        catch (SysPostInUseException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>读取岗位下拉选项；Java 原路由不要求独立的岗位菜单权限。</summary>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为全部岗位。</returns>
    [Authorize]
    [HttpGet("optionselect")]
    public async Task<ActionResult<AjaxResult>> OptionSelect(CancellationToken cancellationToken)
    {
        var rows = await service.FindAllAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    private static IReadOnlyList<long> ParseIds(string value)
    {
        var ids = new List<long>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            ids.Add(id);
        }

        return ids.Distinct().ToArray();
    }
}
