/*
 * @description 提供 Java CarExceptRecordController 对应的异常追缴流水查询、维护、导入与导出接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>异常追缴流水管理 API，对应 Java /manager/exceptrecord。</summary>
/// <param name="service">异常追缴流水查询、保存、统计与生命周期应用服务。</param>
/// <param name="excelService">与 Java exportCarExcept.xlsx 兼容的流式分页导出服务。</param>
/// <param name="importService">原多级表头 XLSX 导入服务。</param>
[ApiController]
[Authorize]
[Route("/manager/exceptrecord")]
public sealed class CarExceptRecordController(
    ICarExceptRecordService service,
    ICarExceptRecordExcelService excelService,
    ICarExceptRecordImportService importService) : ControllerBase
{
    /// <summary>按异常流水筛选条件分页查询。</summary>
    /// <param name="query">对应 Java CarExceptRecordMapper 查询参数。</param>
    /// <param name="pageNum">一基页码，默认 1。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("list")]
    public Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarExceptRecordQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default) =>
        QueryPageAsync(query, pageNum, pageSize, organizationMode: false, cancellationToken);

    /// <summary>按车牌号查询异常流水；空车牌按 Java 兼容规则转换为不可能匹配值 -1。</summary>
    /// <param name="query">异常流水查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listCarNo")]
    public Task<ActionResult<TableDataInfo>> ListCarNo(
        [FromQuery] CarExceptRecordQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.CarNo)) query.CarNo = "-1";
        return QueryPageAsync(query, pageNum, pageSize, organizationMode: false, cancellationToken);
    }

    /// <summary>按管理中心查询异常流水，并按差额金额倒序排列。</summary>
    /// <param name="query">含 EpsId/OrgId 和其他 Mapper 条件的查询参数。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    /// <remarks>未提供 EpsId 时保留 Java 的 -1 默认筛选，不会静默返回跨单位全量数据。</remarks>
    [HttpGet("listCarOrgId")]
    public Task<ActionResult<TableDataInfo>> ListCarOrgId(
        [FromQuery] CarExceptRecordQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        query.EpsId ??= -1L;
        query.OrgId ??= query.EpsId;
        return QueryPageAsync(query, pageNum, pageSize, organizationMode: true, cancellationToken);
    }

    /// <summary>按补缴单的异常流水 ID 集合查询记录。</summary>
    /// <param name="query">ExceptIds 为逗号分隔异常流水 ID。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listExceptId")]
    public Task<ActionResult<TableDataInfo>> ListExceptId(
        [FromQuery] CarExceptRecordQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.ExceptIds)) query.ExceptIds = "-1";
        return QueryPageAsync(query, pageNum, pageSize, organizationMode: false, cancellationToken);
    }

    /// <summary>按车牌统计异常流水数量、差额金额、应缴金额和收费金额。</summary>
    /// <param name="query">车牌号和可选状态筛选；空车牌按 Java 规则转换为 -1。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为异常流水汇总对象。</returns>
    [HttpGet("exceptRecordCount")]
    public async Task<ActionResult<AjaxResult>> ExceptRecordCount(
        [FromQuery] CarExceptRecordQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.CarNo)) query.CarNo = "-1";
        var count = await service.CountByPlateAsync(query.CarNo, query.Status, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(count));
    }

    /// <summary>读取异常流水详情。</summary>
    /// <param name="id">异常流水主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为异常流水；不存在时 data 为 null。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增异常流水。</summary>
    /// <param name="item">异常流水实体。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>与 Java AjaxResult 兼容的保存结果。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarExceptRecord item, CancellationToken cancellationToken = default)
    {
        var result = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return SaveResponse(result);
    }

    /// <summary>修改异常流水。</summary>
    /// <param name="item">必须包含有效流水 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>与 Java AjaxResult 兼容的保存结果。</returns>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarExceptRecord item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
            return Ok(AjaxResult.Error("修改异常流水必须提供记录 ID。"));
        var result = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken)
            .ConfigureAwait(false);
        return SaveResponse(result);
    }

    /// <summary>批量软删除异常流水；任一记录已被有效补缴单引用时整个请求回滚。</summary>
    /// <param name="ids">逗号分隔的异常流水 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>AjaxResult.data 为受影响行数。</returns>
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ParseIds(ids, 200);
        if (parsed.Count == 0)
            return Ok(AjaxResult.Error("异常流水 ID 不能为空或格式无效。"));

        var result = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return result.Status switch
        {
            CarExceptRecordDeleteStatus.Deleted => Ok(AjaxResult.Success(result.AffectedRows)),
            CarExceptRecordDeleteStatus.BlockedByConfirmation => Ok(AjaxResult.Error("删除失败，车辆异常流水已补缴！")),
            CarExceptRecordDeleteStatus.NotFound => Ok(AjaxResult.Error("异常流水不存在或已删除。")),
            _ => Ok(AjaxResult.Error())
        };
    }

    /// <summary>查询异常流水关联的补缴单 ID；没有有效关联返回 -1。</summary>
    /// <param name="id">异常流水 ID。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为补缴单 ID。</returns>
    [HttpGet("getConfirmId/{id}")]
    public async Task<ActionResult<AjaxResult>> GetConfirmId(string id, CancellationToken cancellationToken = default)
    {
        var confirmId = await service.GetConfirmIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(confirmId));
    }

    /// <summary>导出异常流水原 Excel 模板。</summary>
    /// <param name="query">与列表一致的查询筛选条件。</param>
    /// <param name="cancellationToken">数据库查询与工作簿生成取消信号。</param>
    /// <returns>原 exportCarExcept.xlsx 模板填充的 XLSX 文件。</returns>
    [HttpGet("export") ]
    public Task<IActionResult> Export([FromQuery] CarExceptRecordQuery query, CancellationToken cancellationToken = default) =>
        ExportCoreAsync(query, organizationMode: false, cancellationToken);

    /// <summary>按管理中心与差额排序导出异常流水原 Excel 模板。</summary>
    /// <param name="query">必须包含 EpsId 管理中心 ID。</param>
    /// <param name="cancellationToken">数据库查询与工作簿生成取消信号。</param>
    /// <returns>单位模式 XLSX 文件。</returns>
    [HttpGet("exportOrgId") ]
    public Task<IActionResult> ExportOrgId([FromQuery] CarExceptRecordQuery query, CancellationToken cancellationToken = default)
    {
        query.EpsId ??= -1L;
        query.OrgId ??= query.EpsId;
        return ExportCoreAsync(query, organizationMode: true, cancellationToken);
    }

    /// <summary>导入 Java 多级表头异常流水 XLSX 文件。</summary>
    /// <param name="file">原异常流水 Excel 模板文件。</param>
    /// <param name="cancellationToken">文件读取及数据库操作取消信号。</param>
    /// <returns>成功导入结果或最多 100 条行级错误。</returns>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<AjaxResult>> Import(
        [FromForm] IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length <= 0 ||
            !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return Ok(AjaxResult.Error("请上传Excel文件(.xlsx)"));
        if (file.Length > 10 * 1024 * 1024)
            return StatusCode(StatusCodes.Status413PayloadTooLarge, AjaxResult.Error("Excel 文件不能超过 10 MiB。"));

        await using var input = file.OpenReadStream();
        var result = await importService.ImportAsync(
            input, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        if (result.Errors.Count > 0)
            return Ok(AjaxResult.Error("error", result.Errors));
        return Ok(AjaxResult.Success("数据导入成功", result.Items));
    }

    private async Task<ActionResult<TableDataInfo>> QueryPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, bool organizationMode,
        CancellationToken cancellationToken)
    {
        var page = organizationMode
            ? await service.QueryOrganizationPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false)
            : await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    private async Task<IActionResult> ExportCoreAsync(
        CarExceptRecordQuery query, bool organizationMode, CancellationToken cancellationToken)
    {
        var result = await excelService.ExportAsync(query, organizationMode, cancellationToken).ConfigureAwait(false);
        return File(result.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            result.FileName);
    }

    private ActionResult<AjaxResult> SaveResponse(CarExceptRecordSaveResult result) =>
        result.Status switch
        {
            CarExceptRecordSaveStatus.Saved => Ok(AjaxResult.Success("操作成功！", result.Id)),
            CarExceptRecordSaveStatus.TimeOverlap => Ok(AjaxResult.Error("录入区间时间重复！")),
            CarExceptRecordSaveStatus.NotFound => Ok(AjaxResult.Error("异常流水不存在或已删除。")),
            _ => Ok(AjaxResult.Error())
        };

    private long GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) && userId > 0
            ? userId
            : throw new UnauthorizedAccessException("当前登录会话缺少有效用户 ID。");
    }

    private long? GetEpsId()
    {
        var raw = User.FindFirst("ruoyi:eps_id")?.Value;
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private long? GetTenantId()
    {
        var raw = User.FindFirst("ruoyi:tenant_id")?.Value;
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static IReadOnlyList<string> ParseIds(string raw, int limit)
    {
        var ids = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0 || ids.Length > limit || ids.Any(id => id.Length > 50))
            return [];
        return ids;
    }
}