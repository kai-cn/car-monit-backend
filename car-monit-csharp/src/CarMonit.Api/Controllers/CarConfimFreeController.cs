using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Replenishments;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>确认补缴单管理入口，对应 Java /manager/confimfree。</summary>
/// <param name="service">确认补缴单聚合业务服务。</param>
/// <param name="statisticsService">PC 大屏统计服务。</param>
/// <param name="excelService">确认补缴及统计 XLSX 导出服务。</param>
/// <param name="statisticsService">补缴金额和逃费统计业务服务。</param>
[ApiController]
[Route("/manager/confimfree")]
public sealed class CarConfimFreeController(ICarConfimFreeService service,IReplenishmentStatisticsService statisticsService,IReplenishmentExcelService excelService) : ControllerBase
{
    /// <summary>分页查询有效确认补缴单。</summary>
    /// <param name="query">车牌、车辆类型、单位、金额、状态及时间条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarConfimFree query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        var page=await service.QueryPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows,page.Total));
    }

    /// <summary>按车牌号精确查询确认单；未提供车牌时沿用 Java -1 哨兵条件。</summary>
    /// <param name="query">确认补缴单查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [HttpGet("listCarNo")]
    public async Task<ActionResult<TableDataInfo>> ListCarNo(
        [FromQuery] CarConfimFree query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(query.CarNo))query.CarNo="-1";
        var page=await service.QueryPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows,page.Total));
    }

    /// <summary>按车牌统计有效确认补缴单数量和已录入/已处理金额。</summary>
    /// <param name="query">车牌及可选状态条件。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为汇总值；无记录时为 null。</returns>
    [HttpGet("listCount")]
    public async Task<ActionResult<AjaxResult>> ListCount([FromQuery] CarConfimFree query,CancellationToken cancellationToken=default)
    {
        var carNo=string.IsNullOrWhiteSpace(query.CarNo)?"-1":query.CarNo.Trim();
        return Ok(AjaxResult.Success(await service.CountByPlateAsync(carNo,query.Status,cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>读取确认补缴单详情，并装配异常流水和处理明细。</summary>
    /// <param name="id">确认补缴单主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为确认单聚合对象。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id,CancellationToken cancellationToken=default) =>
        Ok(AjaxResult.Success(await service.FindByIdAsync(id,cancellationToken).ConfigureAwait(false)));

    /// <summary>新增确认补缴单，原子检查重复异常流水并更新关联异常状态。</summary>
    /// <param name="item">确认补缴信息和内部处理明细。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult.data 为新确认单 ID。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarConfimFree item,CancellationToken cancellationToken=default) =>
        SaveResponse(await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false));

    /// <summary>修改确认补缴单及其处理明细。</summary>
    /// <param name="item">必须包含确认单 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarConfimFree item,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(item.Id))return BadRequest(AjaxResult.Error("修改确认补缴单必须提供 ID。"));
        return SaveResponse(await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false));
    }

    /// <summary>批量删除确认单、物理删除处理明细并复位异常流水补缴状态。</summary>
    /// <param name="ids">逗号分隔的确认单 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult.data 为实际软删除行数。</returns>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids,CancellationToken cancellationToken=default)
    {
        var values=ids.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(values.Length==0||values.Any(x=>x.Length>50))return Ok(AjaxResult.Error("确认单 ID 不能为空或格式无效。"));
        var result=await service.DeleteAsync(values,cancellationToken).ConfigureAwait(false);
        return result.Status==CarConfimFreeDeleteStatus.Deleted
            ?Ok(AjaxResult.Success(result.AffectedRows))
            :Ok(AjaxResult.Error("确认补缴单不存在。"));
    }

    /// <summary>按逗号分隔的异常流水 ID 查询已有确认补缴单，供前端防止重复补缴。</summary>
    /// <param name="exceptIds">异常流水主键集合。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为已关联的确认单列表。</returns>
    [HttpGet("except/{exceptIds}")]
    public async Task<ActionResult<AjaxResult>> FindByExceptions(string exceptIds,CancellationToken cancellationToken=default)
    {
        var values=exceptIds.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(values.Length==0||values.Any(x=>x.Length>50))return Ok(AjaxResult.Error("异常流水 ID 不能为空或格式无效。"));
        return Ok(AjaxResult.Success(await service.FindByExceptionIdsAsync(values,cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>查询存在异常记录且所有相关异常状态均已关闭的待关注车辆。</summary>
    /// <param name="query">车牌、车型、车种和单位筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [HttpGet("concernedList")]
    public async Task<ActionResult<TableDataInfo>> ConcernedList(
        [FromQuery] CarConfimFree query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        var page=await service.QueryConcernedPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows,page.Total));
    }

    /// <summary>PC 端按管理中心统计逃费类型、车辆数和差额金额。</summary>
    /// <param name="query">日期、管理机构、机构编码及逃费类型筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页行数，最大 200。</param>
    /// <param name="cancellationToken">统计查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo，字段兼容 PCCarStatisticsVO。</returns>
    [HttpGet("carStatics")]
    public async Task<ActionResult<TableDataInfo>> CarStatics(
        [FromQuery] ReplenishmentStatisticsQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        var rows=await statisticsService.GetPcCarStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        var size=Math.Clamp(pageSize,1,200);
        var page=Math.Max(1,pageNum);
        var pageRows=rows.Skip(checked((page-1)*size)).Take(size).ToArray();
        return Ok(TableDataInfo.From(pageRows,rows.Count));
    }

    /// <summary>导出确认补缴清单。</summary>
    /// <param name="query">与列表查询相同的确认单筛选条件。</param>
    /// <param name="cancellationToken">分页数据库读取和工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件，单次最多导出 10000 行。</returns>
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarConfimFree query,CancellationToken cancellationToken=default)
    {
        var result=await excelService.ExportConfirmListAsync(query,concerned:false,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
    }

    /// <summary>导出待关注车辆清单，并翻译车型、车种和逃费类型字典。</summary>
    /// <param name="query">待关注车辆筛选条件。</param>
    /// <param name="cancellationToken">分页读取和工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件，单次最多导出 10000 行。</returns>
    [HttpGet("exportConcernedList")]
    public async Task<IActionResult> ExportConcernedList([FromQuery] CarConfimFree query,CancellationToken cancellationToken=default)
    {
        var result=await excelService.ExportConfirmListAsync(query,concerned:true,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
    }

    /// <summary>导出 PC 端按管理中心分组的逃费类型统计。</summary>
    /// <param name="query">统计日期范围、机构和逃费类型筛选条件。</param>
    /// <param name="cancellationToken">统计查询及工作簿生成取消信号。</param>
    /// <returns>Excel XLSX 文件。</returns>
    [HttpGet("exportCarStatics")]
    public async Task<IActionResult> ExportCarStatics([FromQuery] ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var result=await excelService.ExportPcCarStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        return File(result.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",result.FileName);
    }

    private ActionResult<AjaxResult> SaveResponse(CarConfimFreeSaveResult result) =>
        result.Status switch
        {
            CarConfimFreeSaveStatus.Saved=>Ok(AjaxResult.Success("操作成功！",result.Id)),
            CarConfimFreeSaveStatus.MissingExceptionRecords=>Ok(AjaxResult.Error("请选择车辆异常流水！")),
            CarConfimFreeSaveStatus.AlreadyReplenished=>Ok(AjaxResult.Error("车辆补缴单已追缴，请勿重复补缴！")),
            CarConfimFreeSaveStatus.AmountMismatch=>Ok(AjaxResult.Error("录入信息的拆分金额和处理信息的拆分金额合计不等于逃费金额！")),
            CarConfimFreeSaveStatus.NotFound=>NotFound(AjaxResult.Error("确认补缴单不存在。")),
            _=>Ok(AjaxResult.Error())
        };

    private long GetUserId()
    {
        var raw=User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>0
            ?value:throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }
    private long? GetEpsId()=>long.TryParse(User.FindFirst("ruoyi:eps_id")?.Value,out var value)?value:null;
    private long? GetTenantId()=>long.TryParse(User.FindFirst("ruoyi:tenant_id")?.Value,out var value)?value:null;
}
