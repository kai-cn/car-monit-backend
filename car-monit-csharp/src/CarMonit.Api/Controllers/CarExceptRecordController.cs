using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>异常车辆流水管理入口，对应 Java /manager/exceptrecord。</summary>
/// <param name="service">异常流水业务服务。</param>
/// <param name="excelService">原 Java exportCarExcept.xlsx 模板导出服务。</param>
/// <param name="importService">原 Java 22 逻辑列/三行表头 XLSX 导入服务。</param>
[ApiController]
[Route("/manager/exceptrecord")]
public sealed class CarExceptRecordController(ICarExceptRecordService service, ICarExceptRecordExcelService excelService, ICarExceptRecordImportService importService) : ControllerBase
{
    /// <summary>按异常车辆流水条件查询列表。</summary>
    /// <param name="query">与 Java CarExceptRecordMapper 默认列表筛选项对应。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("list")]
    public Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarExceptRecordQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default) =>
        PageAsync(query,pageNum,pageSize,false,cancellationToken);

    /// <summary>按车牌号精确查询异常流水；车牌号缺失时使用 Java 哨兵值 -1。</summary>
    /// <param name="query">异常流水查询项。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listCarNo")]
    public Task<ActionResult<TableDataInfo>> ListCarNo(
        [FromQuery] CarExceptRecordQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(query.CarNo))query.CarNo="-1";
        return PageAsync(query,pageNum,pageSize,false,cancellationToken);
    }

    /// <summary>按录入单位查询，并按差额倒序展示异常流水。</summary>
    /// <param name="query">包含 epsId 或 orgId 的单位筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listCarOrgId")]
    public async Task<ActionResult<TableDataInfo>> ListCarOrgId(
        [FromQuery] CarExceptRecordQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        if(!query.EpsId.HasValue&&string.IsNullOrWhiteSpace(query.OrgId))query.EpsId=-1;
        var page=await service.QueryOrganizationPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        var result=TableDataInfo.From(page.Rows,page.Total);
        result.Code=AjaxResult.SuccessCode;
        result.Msg="查询成功";
        return Ok(result);
    }

    /// <summary>按默认异常流水筛选条件导出原 Java exportCarExcept.xlsx 模板。</summary>
    /// <param name="query">默认列表查询条件。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>三层表头、21 列原布局的 XLSX 下载文件。</returns>
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarExceptRecordQuery query,CancellationToken cancellationToken=default)
    {
        var file=await excelService.ExportAsync(query,false,cancellationToken).ConfigureAwait(false);
        return File(file.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",file.FileName);
    }

    /// <summary>按单位列表创建日期和差额倒序规则导出原 Java exportCarExcept.xlsx 模板。</summary>
    /// <param name="query">单位查询条件；未提供 epsId 时按 Java 规则使用 -1。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>按单位模式筛选的 XLSX 下载文件。</returns>
    [HttpGet("exportOrgId")]
    public async Task<IActionResult> ExportOrganization([FromQuery] CarExceptRecordQuery query,CancellationToken cancellationToken=default)
    {
        if(!query.EpsId.HasValue&&string.IsNullOrWhiteSpace(query.OrgId))query.EpsId=-1;
        var file=await excelService.ExportAsync(query,true,cancellationToken).ConfigureAwait(false);
        return File(file.Content,"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",file.FileName);
    }

    /// <summary>按逗号分隔的异常流水 ID 集合查询；未提供时使用 Java 哨兵值 -1。</summary>
    /// <param name="query">异常流水查询项。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listExceptId")]
    public Task<ActionResult<TableDataInfo>> ListExceptId(
        [FromQuery] CarExceptRecordQuery query,[FromQuery] int pageNum=1,
        [FromQuery] int pageSize=10,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(query.ExceptIds))query.ExceptIds="-1";
        return PageAsync(query,pageNum,pageSize,false,cancellationToken);
    }

    /// <summary>按车牌号统计未删除异常流水数量、差额、应缴金额和收费金额。</summary>
    /// <param name="query">车牌号及可选补缴状态。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为汇总行；没有异常记录时为 null。</returns>
    [HttpGet("exceptRecordCount")]
    public async Task<ActionResult<AjaxResult>> ExceptRecordCount(
        [FromQuery] CarExceptRecordQuery query,CancellationToken cancellationToken=default)
    {
        var carNo=string.IsNullOrWhiteSpace(query.CarNo)?"-1":query.CarNo.Trim();
        var result=await service.CountByPlateAsync(carNo,query.Status,cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(result));
    }

    /// <summary>读取异常流水详情。</summary>
    /// <param name="id">异常流水主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为异常流水；未找到时为 null。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id,CancellationToken cancellationToken=default)
    {
        var item=await service.FindByIdAsync(id,cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增异常车辆流水；若同车牌时间段重叠则返回原 Java 错误消息。</summary>
    /// <param name="item">异常流水字段。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult.data 为新流水 ID。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarExceptRecord item,CancellationToken cancellationToken=default)
    {
        var result=await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false);
        return SaveResponse(result);
    }

    /// <summary>修改异常车辆流水；重叠区间检查会排除正在修改的记录。</summary>
    /// <param name="item">必须包含有效异常流水 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarExceptRecord item,CancellationToken cancellationToken=default)
    {
        if(string.IsNullOrWhiteSpace(item.Id))return BadRequest(AjaxResult.Error("修改异常流水必须提供流水 ID。"));
        var result=await service.SaveAsync(item,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false);
        return SaveResponse(result);
    }

    /// <summary>批量软删除异常流水；任一 ID 已被有效补缴单引用时整批拒绝。</summary>
    /// <param name="ids">逗号分隔的异常流水主键。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult.data 为实际软删除行数。</returns>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids,CancellationToken cancellationToken=default)
    {
        var parsed=ids.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        if(parsed.Length==0||parsed.Any(x=>x.Length>50))return Ok(AjaxResult.Error("异常流水 ID 不能为空或格式无效。"));
        var result=await service.DeleteAsync(parsed,cancellationToken).ConfigureAwait(false);
        return result.Status switch
        {
            CarExceptRecordDeleteStatus.Deleted=>Ok(AjaxResult.Success(result.AffectedRows)),
            CarExceptRecordDeleteStatus.HasReplenishment=>Ok(AjaxResult.Error("删除失败，车辆异常流水已补缴！")),
            _=>Ok(AjaxResult.Error())
        };
    }

    /// <summary>按异常流水 ID 读取关联的补缴单 ID；未关联时返回 -1。</summary>
    /// <param name="id">异常流水主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为补缴单 ID 或 -1。</returns>
    [HttpGet("getConfirmId/{id}")]
    public async Task<ActionResult<AjaxResult>> GetConfirmId(string id,CancellationToken cancellationToken=default)
    {
        var confirmId=await service.GetConfirmIdAsync(id,cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(confirmId));
    }

    /// <summary>导入 Java carExceptExport.xlsx 多级表头异常流水，完成字典/车牌/收费站转换后按车牌和入口时间 upsert。</summary>
    /// <param name="file">原始 xlsx 文件，必须包含三行表头及 21 列数据区域。</param>
    /// <param name="cancellationToken">文件、字典、ODS 查询和数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为导入记录；校验失败时为最多 100 条 Excel 行级错误。</returns>
    /// <remarks>文件最大 10 MiB，最多处理 10000 行；全部校验通过后才开始车辆和流水写入。</remarks>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<AjaxResult>> Import(
        [FromForm] IFormFile? file,CancellationToken cancellationToken=default)
    {
        if(file is null||file.Length<=0)
            return Ok(AjaxResult.Error("请上传Excel文件(.xlsx)"));
        if(file.Length>10*1024*1024)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,AjaxResult.Error("Excel 文件不能超过 10 MiB。"));
        if(!string.Equals(Path.GetExtension(file.FileName),".xlsx",StringComparison.OrdinalIgnoreCase))
            return Ok(AjaxResult.Error("请上传Excel文件(.xlsx)"));

        await using var input=file.OpenReadStream();
        var result=await importService.ImportAsync(
            input,GetUserId(),GetEpsId(),GetTenantId(),cancellationToken).ConfigureAwait(false);
        if(result.Errors.Count>0)
            return Ok(AjaxResult.Error("error",result.Errors));
        return Ok(AjaxResult.Success("数据导入成功",result.Items));
    }

    private async Task<ActionResult<TableDataInfo>> PageAsync(
        CarExceptRecordQuery query,int pageNum,int pageSize,bool organizationMode,CancellationToken cancellationToken)
    {
        var page=organizationMode
            ? await service.QueryOrganizationPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false)
            : await service.QueryPageAsync(query,pageNum,pageSize,cancellationToken).ConfigureAwait(false);
        var result=TableDataInfo.From(page.Rows,page.Total);
        result.Code=AjaxResult.SuccessCode;
        result.Msg="查询成功";
        return Ok(result);
    }

    private ActionResult<AjaxResult> SaveResponse(CarExceptRecordSaveResult result) =>
        result.Status switch
        {
            CarExceptRecordSaveStatus.Saved=>Ok(AjaxResult.Success("操作成功！",result.Id)),
            CarExceptRecordSaveStatus.TimeOverlap=>Ok(AjaxResult.Error("录入区间时间重复！")),
            CarExceptRecordSaveStatus.NotFound=>NotFound(AjaxResult.Error("异常车辆流水不存在。")),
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
