using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Replenishments;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>补缴处理明细管理入口，对应 Java /manager/aduitfree。</summary>
/// <param name="service">补缴处理明细业务服务。</param>
/// <param name="statisticsService">PC 堵漏增收统计服务。</param>
/// <param name="excelService">补缴明细及统计 XLSX 导出服务。</param>
/// <param name="statisticsService">补缴金额和逃费统计业务服务。</param>
[ApiController]
[Route("/manager/aduitfree")]
public sealed class CarAduitFreeController(ICarAduitFreeService service,IReplenishmentStatisticsService statisticsService,IReplenishmentExcelService excelService) : ControllerBase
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

    /// <summary>PC 端按单位统计堵漏增收金额和去重车牌数。</summary>
    /// <param name="query">管理机构、车牌、月份/日期范围和 suo/zhan 统计口径。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页行数，最大 200。</param>
    /// <param name="cancellationToken">统计查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo，字段兼容 PCIncomeStaticsVO。</returns>
    [HttpGet("incomeStatics")]
    public async Task<ActionResult<TableDataInfo>> IncomeStatics(
        [FromQuery] ReplenishmentStatisticsQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        var rows=await statisticsService.GetPcIncomeStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        var size=Math.Clamp(pageSize,1,200);
        var page=Math.Max(1,pageNum);
        var pageRows=rows.Skip(checked((page-1)*size)).Take(size).ToArray();
        return Ok(TableDataInfo.From(pageRows,rows.Count));
    }

    /// <summary>按单位查询补缴处理与确认单合并后的堵漏增收明细。</summary>
    /// <param name="query">单位 ID、车牌和日期筛选条件；未提供单位 ID 时沿用 Java -1 哨兵值。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页行数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [HttpGet("incomeDetailList")]
    public async Task<ActionResult<TableDataInfo>> IncomeDetailList(
        [FromQuery] ReplenishmentStatisticsQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(query.OrgId))query.OrgId="-1";
        var page=await statisticsService.GetIncomeDetailsAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows,page.Total));
    }

    /// <summary>导出补缴处理明细清单。</summary>
    /// <param name="query">补缴处理单位、人员、金额及日期筛选条件。</param>
    /// <param name="cancellationToken">分页读取和工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件，单次最多导出 10000 行。</returns>
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarAduitFreeQuery query,CancellationToken cancellationToken=default)
    {
        var result=await excelService.ExportAduitListAsync(query,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
    }

    /// <summary>导出 PC 端堵漏增收汇总。</summary>
    /// <param name="query">单位、车牌、日期和 suo/zhan 统计口径。</param>
    /// <param name="cancellationToken">统计查询及工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件。</returns>
    [HttpGet("exportIncomeStatics")]
    public async Task<IActionResult> ExportIncomeStatics([FromQuery] ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var result=await excelService.ExportIncomeStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
    }

    /// <summary>导出堵漏增收明细。</summary>
    /// <param name="query">单位 ID、车牌和日期筛选条件。</param>
    /// <param name="cancellationToken">分页读取和工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件，单次最多导出 10000 行。</returns>
    [HttpGet("exportIncomeDetailList")]
    public async Task<IActionResult> ExportIncomeDetailList([FromQuery] ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(query.OrgId))query.OrgId="-1";
        var result=await excelService.ExportIncomeDetailsAsync(query,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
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
