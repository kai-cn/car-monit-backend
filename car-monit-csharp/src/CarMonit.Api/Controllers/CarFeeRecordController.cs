using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>收费关联记录管理接口，对应 Java /manager/feerecord 路由。</summary>
/// <param name="service">收费记录查询和维护应用服务。</param>
/// <param name="excelService">收费记录 XLSX 导出服务。</param>
[ApiController]
[Route("/manager/feerecord")]
public sealed class CarFeeRecordController(ICarFeeRecordService service, ICarFeeRecordExcelService excelService) : ControllerBase
{
    /// <summary>分页查询当前有效收费关联记录。</summary>
    /// <param name="query">与 Java Mapper 字段筛选一致的查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，服务端限制 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 响应。</returns>
    [Authorize(Policy = "perm:manager:feerecord:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List([FromQuery] CarFeeRecordQuery query,
        [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>导出与 Java ExcelUtil 注解列顺序一致的 XLSX 文件。</summary>
    /// <param name="query">与列表相同的筛选条件。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>收费记录 XLSX 附件。</returns>
    [Authorize(Policy = "perm:manager:feerecord:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarFeeRecordQuery query, CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    /// <summary>读取收费关联记录详情；保持 Java Mapper 不追加逻辑删除筛选的行为。</summary>
    /// <param name="id">收费记录主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为收费记录或 null。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增收费关联记录。</summary>
    /// <param name="item">收费记录；关联异常流水 ID 必填。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为收费记录 ID。</returns>
    [Authorize(Policy = "perm:manager:feerecord:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarFeeRecord item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改收费关联记录；仅更新非 null 字段，与 MyBatis-Plus NOT_NULL 策略对齐。</summary>
    /// <param name="item">必须提供已有记录 ID。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为收费记录 ID。</returns>
    [Authorize(Policy = "perm:manager:feerecord:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarFeeRecord item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id)) return BadRequest(AjaxResult.Error("修改收费记录必须提供记录 ID。"));
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>按逗号分隔 ID 批量软删除收费关联记录。</summary>
    /// <param name="ids">收费记录主键集合。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为实际更新行数。</returns>
    [Authorize(Policy = "perm:manager:feerecord:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0) return Ok(AjaxResult.Error("收费记录 ID 不能为空或格式无效。"));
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
    private long? GetEpsId() => long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, out var value) ? value : null;
    private long? GetTenantId() => long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, out var value) ? value : null;
}
