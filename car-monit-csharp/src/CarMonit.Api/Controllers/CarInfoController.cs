using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>车辆信息管理接口，对应 Java /manager/carinfo 路由。</summary>
/// <param name="service">车辆档案应用服务。</param>
/// <param name="excelService">车辆档案 XLSX 模板导入/导出应用服务。</param>
[ApiController]
[Route("/manager/carinfo")]
public sealed class CarInfoController(ICarInfoService service, ICarInfoExcelService excelService) : ControllerBase
{
    /// <summary>按车辆属性分页查询列表。</summary>
    /// <param name="query">对应 Java CarInfoMapper 的查询条件。</param>
    /// <param name="pageNum">一基页码，默认 1。</param>
    /// <param name="pageSize">每页记录数，服务端限制为 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [Authorize(Policy = "perm:manager:carinfo:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarInfo query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>提供弹窗选择使用的车辆列表；保留 Java listAll 的授权规则。</summary>
    /// <param name="query">车辆查询条件。</param>
    /// <param name="pageNum">一基页码，默认 1。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo 格式。</returns>
    [HttpGet("listAll")]
    public async Task<ActionResult<TableDataInfo>> ListAll(
        [FromQuery] CarInfo query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>读取车辆档案详情。</summary>
    /// <param name="id">车辆主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为车辆档案；不存在时返回 data=null。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增车辆信息；重复车牌按 Java 业务错误消息返回。</summary>
    /// <param name="item">车辆档案请求，车牌号必填。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>AjaxResult.data 为新车辆 ID。</returns>
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] CarInfo item, CancellationToken cancellationToken)
    {
        item.TenantId = GetTenantId();
        var result = await service.SaveAsync(item, GetUserId(), GetEpsId(), cancellationToken).ConfigureAwait(false);
        return ToSaveResponse(result);
    }

    /// <summary>修改车辆信息；只更新请求中非 null 的字段，以兼容 MyBatis-Plus NOT_NULL 更新策略。</summary>
    /// <param name="item">必须包含有效车辆 ID 和车牌号。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [Authorize(Policy = "perm:manager:carinfo:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] CarInfo item, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            return BadRequest(AjaxResult.Error("修改车辆信息必须提供车辆 ID。"));
        }

        item.TenantId = GetTenantId();
        var result = await service.SaveAsync(item, GetUserId(), GetEpsId(), cancellationToken).ConfigureAwait(false);
        return ToSaveResponse(result);
    }

    /// <summary>按逗号分隔的车辆 ID 批量逻辑删除。</summary>
    /// <param name="ids">车辆主键集合。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>AjaxResult.data 为实际受影响行数。</returns>
    [Authorize(Policy = "perm:manager:carinfo:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken)
    {
        var parsed = ParseIds(ids);
        if (parsed.Count == 0)
        {
            return Ok(AjaxResult.Error("车辆 ID 不能为空或格式无效。"));
        }

        var deleted = await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(deleted));
    }


    /// <summary>按原 Java EasyPOI 模板导出车辆档案 XLSX 文件。</summary>
    /// <param name="query">与列表一致的车辆筛选条件。</param>
    /// <param name="cancellationToken">数据库查询和 Excel 生成取消信号。</param>
    /// <returns>application/vnd.openxmlformats-officedocument.spreadsheetml.sheet 文件流。</returns>
    /// <remarks>最大导出 10000 行；超过上限返回业务错误，避免将无界列表全部载入 Web 工作进程内存。</remarks>
    [Authorize(Policy = "perm:manager:carinfo:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] CarInfo query, CancellationToken cancellationToken = default)
    {
        var result = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(
            result.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            result.FileName);
    }

    /// <summary>按原车辆模板导入 XLSX，并在写库前完成表头、字段格式和字典标签校验。</summary>
    /// <param name="file">字段顺序必须与 Java carInfo.xlsx 一致的 XLSX 文件。</param>
    /// <param name="cancellationToken">文件读取、字典回源和数据库操作取消信号。</param>
    /// <returns>导入成功记录或最多 100 条行级校验错误。</returns>
    /// <remarks>
    /// 文件最大 10 MiB、数据最多 10000 行。所有格式/字典验证完成后才开始 upsert；
    /// 数据库执行阶段若发生故障，已完成的单行事务不会自动回滚为整份文件事务。
    /// </remarks>
    [HttpPost("import")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<AjaxResult>> Import(
        [FromForm] IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length <= 0)
        {
            return Ok(AjaxResult.Error("请上传Excel文件(.xlsx)"));
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                AjaxResult.Error("Excel 文件不能超过 10 MiB。"));
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(AjaxResult.Error("请上传Excel文件(.xlsx)"));
        }

        await using var input = file.OpenReadStream();
        var result = await excelService.ImportAsync(
            input, GetUserId(), GetEpsId(), cancellationToken).ConfigureAwait(false);

        if (result.Errors.Count > 0)
        {
            return Ok(AjaxResult.Error("error", result.Errors));
        }

        return Ok(AjaxResult.Success("数据导入成功", result.Items));
    }

    private ActionResult<AjaxResult> ToSaveResponse(CarInfoSaveResult result) =>
        result.Status switch
        {
            CarInfoSaveStatus.Saved => Ok(AjaxResult.Success("操作成功！", result.Id)),
            CarInfoSaveStatus.DuplicatePlate => Ok(AjaxResult.Error("车牌号存在重复，请确定！")),
            CarInfoSaveStatus.NotFound => NotFound(AjaxResult.Error("车辆信息不存在。")),
            _ => StatusCode(StatusCodes.Status500InternalServerError, AjaxResult.Error())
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
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var epsId) ? epsId : null;
    }

    private long? GetTenantId()
    {
        var raw = User.FindFirst("ruoyi:tenant_id")?.Value;
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var tenantId) ? tenantId : null;
    }

    private static IReadOnlyList<string> ParseIds(string raw)
    {
        var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts.Any(part => part.Length > 50))
        {
            return [];
        }

        return parts.Distinct(StringComparer.Ordinal).ToArray();
    }
}
