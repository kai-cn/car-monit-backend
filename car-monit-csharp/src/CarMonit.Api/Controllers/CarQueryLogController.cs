using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>后台业务查询审计管理接口，对应 Java /manager/querylog 路由。</summary>
/// <param name="service">查询审计记录应用服务。</param>
/// <param name="excelService">原 queryLog.xlsx 模板导出服务。</param>
[ApiController]
[Route("/manager/querylog")]
public sealed class CarQueryLogController(ICarQueryLogService service, ICarQueryLogExcelService excelService) : ControllerBase
{
    /// <summary>分页查询未逻辑删除的查询日志。</summary>
    [Authorize(Policy = "perm:manager:querylog:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List([FromQuery] CarQueryLogQuery query,
        [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>读取查询日志详情；详情 SQL 遵循 Java 行为，不附加软删除条件。</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增当前用户的查询日志记录；用户标识和客户端 IP 由认证上下文设置。</summary>
    [Authorize(Policy = "perm:manager:querylog:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarQueryLog item, CancellationToken cancellationToken = default)
    {
        var actorId = GetUserId();
        item.UserId = actorId.ToString(CultureInfo.InvariantCulture);
        item.UserName = User.FindFirst("ruoyi:real_name")?.Value ?? User.Identity?.Name;
        item.UserIp = HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString();
        var id = await service.SaveAsync(item, actorId, GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改查询日志内容；原始记录所属用户字段不由请求体更改。</summary>
    [Authorize(Policy = "perm:manager:querylog:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarQueryLog item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id)) return BadRequest(AjaxResult.Error("修改查询日志必须提供记录 ID。"));
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除查询日志。</summary>
    [Authorize(Policy = "perm:manager:querylog:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0) return Ok(AjaxResult.Error("查询日志 ID 不能为空或格式无效。"));
        return Ok(AjaxResult.Success(await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>按原 queryLog.xlsx 模板导出筛选后的查询日志。</summary>
    [Authorize(Policy = "perm:manager:querylog:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarQueryLogQuery query, CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    private long GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value : throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }
    private long? GetEpsId() => long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, out var value) ? value : null;
    private long? GetTenantId() => long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, out var value) ? value : null;
}
