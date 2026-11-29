/*
 * @description 迁移 Java SysDictDataController 的列表、字典读取和 CRUD 接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统字典数据管理及前端字典选项读取接口。</summary>
/// <param name="service">字典 MySQL/Redis 业务服务。</param>
/// <param name="versions">跨服务字典版本服务。</param>
/// <param name="logger">版本失效异常日志。</param>
[ApiController]
[Route("/system/dict/data")]
public sealed class SysDictDataController(
    ISysDictDataService service,
    IDictVersionService versions,
    ILogger<SysDictDataController> logger) : ControllerBase
{
    /// <summary>按类型、标签、状态筛选字典数据列表。</summary>
    /// <param name="query">字典筛选条件。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">每页数量，最大 200。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>RuoYi TableDataInfo；字典表规模小，查询结果在服务层分页前加载。</returns>
    [Authorize(Policy = "perm:system:dict:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysDictDataQuery query, [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var rows = await service.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        var page = Math.Max(1, pageNum);
        var size = Math.Clamp(pageSize, 1, 200);
        var pageRows = rows.Skip(checked((page - 1) * size)).Take(size).ToArray();
        var result = TableDataInfo.From(pageRows, rows.Count);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>导出字典数据为 UTF-8 CSV。</summary>
    /// <param name="query">字典筛选条件。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>CSV 下载；Java XLSX 导出格式是待补齐的兼容差异。</returns>
    [Authorize(Policy = "perm:system:dict:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysDictDataQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        if (rows.Count > 20_000)
            return BadRequest(AjaxResult.Error("导出记录超过20000条，请缩小筛选范围。"));

        var csv = new StringBuilder();
        csv.AppendLine("字典编码,字典排序,字典标签,字典键值,字典类型,CSS类名,列表样式,是否默认,状态,备注");
        foreach (var item in rows)
        {
            csv.AppendJoin(',', new[]
            {
                Csv(item.DictCode?.ToString(CultureInfo.InvariantCulture)),
                Csv(item.DictSort.ToString(CultureInfo.InvariantCulture)),
                Csv(item.DictLabel), Csv(item.DictValue), Csv(item.DictType), Csv(item.CssClass),
                Csv(item.ListClass), Csv(item.IsDefault), Csv(item.Status), Csv(item.Remark)
            });
            csv.AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "字典数据.csv");
    }

    /// <summary>按字典编码读取单项详情。</summary>
    /// <param name="dictCode">字典自增主键。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>AjaxResult.data 是字典实体或 null。</returns>
    [Authorize(Policy = "perm:system:dict:query")]
    [HttpGet("{dictCode:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long dictCode, CancellationToken cancellationToken)
    {
        var item = await service.FindByIdAsync(dictCode, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>按类型获取 status=0 字典选项。</summary>
    /// <param name="dictType">字典类型。</param>
    /// <param name="cancellationToken">Redis/MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为按 dict_sort 升序排列的数组。</returns>
    [HttpGet("type/{dictType}")]
    public async Task<ActionResult<AjaxResult>> GetByType(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await service.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>按逗号分隔的多个字典类型读取，并按 dictType 分组返回。</summary>
    /// <param name="dictTypes">多个字典类型，可包含逗号分隔符。</param>
    /// <param name="cancellationToken">Redis/MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 是 dictType 到字典项数组的对象。</returns>
    [HttpGet("typemore/{dictTypes}")]
    public async Task<ActionResult<AjaxResult>> GetByTypes(
        string dictTypes, CancellationToken cancellationToken)
    {
        var rows = await service.FindByTypesAsync(dictTypes, cancellationToken).ConfigureAwait(false);
        var result = rows.GroupBy(item => item.DictType, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        return Ok(AjaxResult.Success(result));
    }

    /// <summary>新增字典项并递增 sysdict 版本。</summary>
    /// <param name="item">字典数据模型。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult.data 为新字典编码。</returns>
    [Authorize(Policy = "perm:system:dict:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] SysDictData item, CancellationToken cancellationToken)
    {
        item.CreateBy = User.Identity?.Name;
        var id = await service.CreateAsync(item, cancellationToken).ConfigureAwait(false);
        await BumpVersionsAsync(item.DictType, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(id));
    }

    /// <summary>修改字典项，按原/新类型清理缓存并递增字典版本。</summary>
    /// <param name="item">必须包含 dictCode 的字典模型。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [Authorize(Policy = "perm:system:dict:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] SysDictData item, CancellationToken cancellationToken)
    {
        item.UpdateBy = User.Identity?.Name;
        var existing = item.DictCode.HasValue
            ? await service.FindByIdAsync(item.DictCode.Value, cancellationToken).ConfigureAwait(false)
            : null;
        var updated = await service.UpdateAsync(item, cancellationToken).ConfigureAwait(false);
        if (updated)
        {
            await BumpVersionsAsync(item.DictType, cancellationToken).ConfigureAwait(false);
            if (string.Equals(existing?.DictType, "plate_color", StringComparison.Ordinal) ||
                string.Equals(item.DictType, "plate_color", StringComparison.Ordinal))
            {
                await BumpVersionsAsync("plate_color", cancellationToken).ConfigureAwait(false);
            }
        }
        return Ok(updated ? AjaxResult.Success() : AjaxResult.Error());
    }

    /// <summary>批量删除字典项并主动失效字典版本。</summary>
    /// <param name="dictCodes">逗号分隔字典编码。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 删除结果。</returns>
    [Authorize(Policy = "perm:system:dict:remove")]
    [HttpDelete("{dictCodes}")]
    public async Task<ActionResult<AjaxResult>> Remove(
        string dictCodes, CancellationToken cancellationToken)
    {
        var ids = ParseIds(dictCodes);
        if (ids.Count == 0) return Ok(AjaxResult.Error("字典编码不能为空。"));
        var plateColor = false;
        foreach (var id in ids)
        {
            var existing = await service.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
            plateColor |= string.Equals(existing?.DictType, "plate_color", StringComparison.Ordinal);
        }

        var count = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
        if (count > 0)
            await BumpVersionsAsync(plateColor ? "plate_color" : null, cancellationToken).ConfigureAwait(false);
        return Ok(count > 0 ? AjaxResult.Success() : AjaxResult.Error());
    }

    private async Task BumpVersionsAsync(string? dictType, CancellationToken cancellationToken)
    {
        try
        {
            await versions.BumpAsync("sysdict", cancellationToken).ConfigureAwait(false);
            if (string.Equals(dictType, "plate_color", StringComparison.Ordinal))
                await versions.BumpAsync("plate_color", cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // 字典版本是主动失效优化，Redis 故障不能回滚已提交的 MySQL 修改。
            logger.LogWarning(exception, "字典版本递增失败，DictType={DictType}", dictType);
        }
    }

    private static IReadOnlyList<long> ParseIds(string value)
    {
        var ids = new List<long>();
        foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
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
