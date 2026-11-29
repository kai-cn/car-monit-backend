/*
 * @description 迁移 Java SysDictTypeController 的字典类型 CRUD、选项和缓存管理接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Persistence;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统字典类型查询、CRUD、选项下拉和缓存刷新接口。</summary>
/// <param name="service">字典类型服务。</param>
[ApiController]
[Route("/system/dict/type")]
public sealed class SysDictTypeController(ISysDictTypeService service) : ControllerBase
{
    /// <summary>分页查询字典类型，兼容名称/类型模糊检索与创建日期范围。</summary>
    /// <param name="query">字典类型筛选字段。</param>
    /// <param name="beginTime">params.beginTime 起始日期。</param>
    /// <param name="endTime">params.endTime 结束日期。</param>
    /// <param name="pageNum">页码。</param>
    /// <param name="pageSize">页大小，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:system:dict:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysDictTypeQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        [FromQuery] int pageNum = 1, [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        var page = await service.QueryAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows.Cast<object?>().ToArray(), page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>返回字典类型下拉选项。</summary>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为所有字典类型。</returns>
    [Authorize(Policy = "perm:system:dict:list")]
    [HttpGet("optionselect")]
    public async Task<ActionResult<AjaxResult>> OptionSelect(CancellationToken cancellationToken)
    {
        var rows = await service.FindAllAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>导出字典类型 CSV。</summary>
    /// <param name="query">字典类型筛选字段。</param>
    /// <param name="beginTime">起始日期。</param>
    /// <param name="endTime">结束日期。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>UTF-8 CSV 文件；Java XLSX 格式仍属兼容差异。</returns>
    [Authorize(Policy = "perm:system:dict:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysDictTypeQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        CancellationToken cancellationToken)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        var result = await service.QueryAsync(query, 1, 200, cancellationToken).ConfigureAwait(false);
        if (result.Total > 200)
            return BadRequest(AjaxResult.Error("导出记录超过200条，请缩小筛选范围。"));

        var csv = new StringBuilder();
        csv.AppendLine("字典主键,字典名称,字典类型,状态,创建人,创建时间,更新人,更新时间,备注");
        foreach (var item in result.Rows)
        {
            csv.AppendJoin(',', new[]
            {
                Csv(item.DictId?.ToString(CultureInfo.InvariantCulture)), Csv(item.DictName), Csv(item.DictType),
                Csv(item.Status), Csv(item.CreateBy),
                Csv(item.CreateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                Csv(item.UpdateBy), Csv(item.UpdateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                Csv(item.Remark)
            });
            csv.AppendLine();
        }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "字典类型.csv");
    }

    /// <summary>按主键读取字典类型详情。</summary>
    /// <param name="dictId">字典类型主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为类型实体。</returns>
    [Authorize(Policy = "perm:system:dict:query")]
    [HttpGet("{dictId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long dictId, CancellationToken cancellationToken)
    {
        var item = await service.FindByIdAsync(dictId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>新增唯一字典类型。</summary>
    /// <param name="item">字典类型模型。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 新增结果。</returns>
    [Authorize(Policy = "perm:system:dict:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysDictType item, CancellationToken cancellationToken)
    {
        try
        {
            item.CreateBy = User.Identity?.Name;
            var id = await service.CreateAsync(item, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(id));
        }
        catch (SysDictTypeConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>修改字典类型；改名时仓储事务会同步更新全部关联字典项。</summary>
    /// <param name="item">需包含 dictId。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:dict:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysDictType item, CancellationToken cancellationToken)
    {
        try
        {
            item.UpdateBy = User.Identity?.Name;
            var changed = await service.UpdateAsync(item, cancellationToken).ConfigureAwait(false);
            return Ok(changed ? AjaxResult.Success() : AjaxResult.Error());
        }
        catch (SysDictTypeConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>批量删除未被任何字典项引用的类型。</summary>
    /// <param name="dictIds">逗号分隔类型主键。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult；仍存在字典数据时返回业务失败。</returns>
    [Authorize(Policy = "perm:system:dict:remove")]
    [HttpDelete("{dictIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string dictIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(dictIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("字典主键不能为空。"));
        try
        {
            var deleted = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
            return Ok(deleted > 0 ? AjaxResult.Success() : AjaxResult.Error());
        }
        catch (SysDictTypeInUseException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>清理所有已知字典类型缓存并递增共享版本。</summary>
    /// <param name="cancellationToken">Redis 操作取消信号。</param>
    /// <returns>AjaxResult 成功响应。</returns>
    [Authorize(Policy = "perm:system:dict:remove")]
    [HttpDelete("refreshCache")]
    public async Task<ActionResult<AjaxResult>> RefreshCache(CancellationToken cancellationToken)
    {
        await service.ClearCacheAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success());
    }

    private static IReadOnlyList<long> ParseIds(string input)
    {
        var ids = new List<long>();
        foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            ids.Add(id);
        }
        return ids.Distinct().ToArray();
    }

    private static string Csv(string? value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
