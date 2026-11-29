using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>车辆白名单管理接口，对应 Java /manager/whiteinfo 路由。</summary>
/// <param name="service">白名单查询、保存及 Redis 快照应用服务。</param>
/// <param name="excelService">原 Java carWhiteInfo.xlsx 模板导出服务。</param>
[ApiController]
[Route("/manager/whiteinfo")]
public sealed class CarWhiteInfoController(ICarWhiteInfoService service, ICarWhiteInfoExcelService excelService) : ControllerBase
{
    /// <summary>分页查询当前有效车辆白名单。</summary>
    /// <param name="query">Java Mapper 字段筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页容量，限制 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:manager:whiteinfo:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] CarWhiteInfoQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var page = await service.QueryPageAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(TableDataInfo.From(page.Rows, page.Total));
    }


    /// <summary>按原 Java carWhiteInfo.xlsx 模板导出白名单并翻译车牌颜色、车型和车种字典。</summary>
    /// <param name="query">与白名单列表一致的筛选条件。</param>
    /// <param name="cancellationToken">数据库读取和工作簿生成取消信号。</param>
    /// <returns>原模板列结构的 XLSX 附件。</returns>
    /// <remarks>当前模板导出限制 10000 条；超过上限返回错误，不将无限制全表一次性加载入内存。</remarks>
    [Authorize(Policy = "perm:manager:whiteinfo:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] CarWhiteInfoQuery query, CancellationToken cancellationToken = default)
    {
        var file = await excelService.ExportAsync(query, cancellationToken).ConfigureAwait(false);
        return File(file.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
    }

    /// <summary>按主键读取白名单详情。</summary>
    /// <param name="id">白名单主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为白名单档案。</returns>
    [HttpGet("{id}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(string id, CancellationToken cancellationToken = default)
    {
        var item = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增白名单；MySQL 提交后刷新 white_car_list Redis 快照。</summary>
    /// <param name="item">车辆白名单字段。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为白名单 ID。</returns>
    [Authorize(Policy = "perm:manager:whiteinfo:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] CarWhiteInfo item, CancellationToken cancellationToken = default)
    {
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>修改白名单并重建 Redis 整体快照。</summary>
    /// <param name="item">必须包含已有白名单 ID。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为白名单 ID。</returns>
    [Authorize(Policy = "perm:manager:whiteinfo:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] CarWhiteInfo item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Id))
            return BadRequest(AjaxResult.Error("修改白名单必须提供 ID。"));
        var id = await service.SaveAsync(item, GetUserId(), GetEpsId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("操作成功！", id));
    }

    /// <summary>批量软删除白名单记录。</summary>
    /// <param name="ids">逗号分隔的白名单主键。</param>
    /// <param name="cancellationToken">数据库写入取消信号。</param>
    /// <returns>AjaxResult.data 为实际受影响记录数。</returns>
    [Authorize(Policy = "perm:manager:whiteinfo:remove")]
    [HttpDelete("{ids}")]
    public async Task<ActionResult<AjaxResult>> Remove(string ids, CancellationToken cancellationToken = default)
    {
        var parsed = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length <= 50).Distinct(StringComparer.Ordinal).ToArray();
        if (parsed.Length == 0) return Ok(AjaxResult.Error("白名单 ID 不能为空或格式无效。"));
        return Ok(AjaxResult.Success(await service.DeleteAsync(parsed, cancellationToken).ConfigureAwait(false)));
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
