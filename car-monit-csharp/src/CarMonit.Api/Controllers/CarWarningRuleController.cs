using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Warnings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>预警规则管理接口，对应 Java /manager/warningrule 路由。</summary>
/// <param name="service">预警规则应用服务。</param>
[ApiController]
[Route("/manager/warningrule")]
public sealed class CarWarningRuleController(ICarWarningRuleService service) : ControllerBase
{
    /// <summary>分页查询有效预警规则。</summary>
    /// <param name="query">与 Java CarWarningRuleMapper.xml 对齐的字段筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，服务端限制 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:manager:warningrule:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarWarningRuleQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }

    /// <summary>读取预警规则详情；按 Java Mapper 语义即使已逻辑删除也允许按 ID 查到。</summary>
    /// <param name="id">规则主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为规则；不存在时为 null。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增预警规则并刷新 Java Redis 订阅范围映射。</summary>
    /// <param name="item">预警规则字段。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为规则 ID。</returns>
    [Authorize(Policy = "perm:manager:warningrule:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarWarningRule item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改预警规则并刷新 Redis 投影。</summary>
    /// <param name="item">必须包含已有规则 ID。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为规则 ID。</returns>
    [Authorize(Policy = "perm:manager:warningrule:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarWarningRule item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改预警规则必须提供规则 ID。"));
        }

        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>按逗号分隔的规则 ID 批量软删除并刷新 Redis 订阅投影。</summary>
    /// <param name="ids">规则主键列表。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为实际受影响规则数。</returns>
    [Authorize(Policy = "perm:manager:warningrule:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0)
        {
            return Ok(AjaxResult.Error("规则 ID 不能为空或格式无效。"));
        }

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

    private long? GetEpsId() =>
        long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value, out var value) ? value : null;

    private long? GetTenantId() =>
        long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value, out var value) ? value : null;
}
