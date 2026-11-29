using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Replenishments;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>补缴处理明细管理入口，对应 Java /manager/aduitfree。</summary>
/// <param name="service">补缴处理明细业务服务。</param>
[ApiController]
[Route("/manager/aduitfree")]
public sealed class CarAduitFreeController(ICarAduitFreeService service) : ControllerBase
{
    /// <summary>分页查询补缴处理明细。</summary>
    /// <param name="query">补缴处理单位、人员、金额与确认单筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarAduitFreeQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        var page=await service.QueryPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows,page.Total));
    }

    /// <summary>读取补缴处理明细详情。</summary>
    /// <param name="id">处理明细主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为处理明细。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id,CancellationToken cancellationToken=default) =>
        Ok(AjaxResult.Success(await service.FindByIdAsync(id,cancellationToken).ConfigureAwait(false)));

    /// <summary>新增补缴处理明细。</summary>
    /// <param name="item">处理单位、人员和金额字段。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为新明细 ID。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarAduitFree item,CancellationToken cancellationToken=default)
    {
        var id=await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！",id));
    }

    /// <summary>修改补缴处理明细。</summary>
    /// <param name="item">必须包含明细主键。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为明细 ID。</returns>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarAduitFree item,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(item.Id))return BadRequest(AjaxResult.Error("修改处理明细必须提供 ID。"));
        var id=await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！",id));
    }

    /// <summary>批量软删除补缴处理明细。</summary>
    /// <param name="ids">逗号分隔的明细 ID。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为实际删除行数。</returns>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids,CancellationToken cancellationToken=default)
    {
        var values=ids.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(values.Length==0||values.Any(x=>x.Length>50))return Ok(AjaxResult.Error("处理明细 ID 不能为空或格式无效。"));
        return Ok(AjaxResult.Success(await service.DeleteAsync(values,cancellationToken).ConfigureAwait(false)));
    }

    private long GetUserId()
    {
        var raw=User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>0
            ?value:throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }
    private long? GetEpsId()=>long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value,out var value)?value:null;
    private long? GetTenantId()=>long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value,out var value)?value:null;
}
