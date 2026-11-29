/*
 * @description 提供 Java CarExceptRecordController 对应的异常追缴记录列表、分页和详情查询。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>异常追缴记录查询 API。</summary>
/// <param name="service">异常追缴查询服务。</param>
[ApiController]
[Authorize]
[Route("/manager/exceptrecord")]
public sealed class CarExceptRecordController(ICarExceptRecordService service) : ControllerBase
{
    /// <summary>分页查询异常追缴记录。</summary>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarExceptRecordQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var result = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(result.Rows, result.Total));
    }

    /// <summary>按主键查询异常追缴记录详情。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }
}
