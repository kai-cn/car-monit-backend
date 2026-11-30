/*
 * @description 迁移 Java SysConfigController 的 /system/config REST 接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using CarMonit.Api.Filters;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统参数配置列表、读取、导出、新增、修改、删除和缓存管理接口。</summary>
/// <param name="service">参数配置业务服务。</param>
[ApiController]
[Route("/system/config")]
public sealed class SysConfigController(ISysConfigService service) : ControllerBase
{
    /// <summary>分页查询参数配置，沿用 Java 名称/键名模糊检索和创建日期范围。</summary>
    /// <param name="query">配置名称、类型、键名和日期筛选。</param>
    /// <param name="beginTime">兼容 Java params.beginTime 查询参数。</param>
    /// <param name="endTime">兼容 Java params.endTime 查询参数。</param>
    /// <param name="pageNum">从 1 开始的页码。</param>
    /// <param name="pageSize">每页数量，最大 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:system:config:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysConfigQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        var page = await service.QueryAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        return Ok(new TableDataInfo
        {
            Rows = page.Rows.Cast<object?>().ToArray(),
            Total = page.Total,
            Code = AjaxResult.SuccessCode,
            Msg = "查询成功"
        });
    }

    /// <summary>导出当前筛选条件的参数配置 CSV；列顺序与 Java SysConfig 一致。</summary>
    /// <param name="query">参数配置筛选条件。</param>
    /// <param name="beginTime">兼容 Java params.beginTime。</param>
    /// <param name="endTime">兼容 Java params.endTime。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>UTF-8 BOM CSV 下载；这是暂时代替 Java XLSX 的兼容实现。</returns>
    [Authorize(Policy = "perm:system:config:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysConfigQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        CancellationToken cancellationToken)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        var rows = await service.QueryAsync(query, 1, 200, cancellationToken).ConfigureAwait(false);
        if (rows.Total > 200)
            return BadRequest(AjaxResult.Error("导出记录超过200条，请缩小筛选范围。"));

        var csv = new StringBuilder();
        csv.AppendLine("参数主键,参数名称,参数键名,参数键值,系统内置,创建人,创建时间,更新人,更新时间,备注");
        foreach (var item in rows.Rows)
        {
            csv.AppendJoin(',', new[]
            {
                Csv(item.ConfigId?.ToString(CultureInfo.InvariantCulture)),
                Csv(item.ConfigName), Csv(item.ConfigKey), Csv(item.ConfigValue), Csv(item.ConfigType),
                Csv(item.CreateBy), Csv(item.CreateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                Csv(item.UpdateBy), Csv(item.UpdateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                Csv(item.Remark)
            });
            csv.AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "参数数据.csv");
    }

    /// <summary>按配置主键读取单项参数。</summary>
    /// <param name="configId">配置主键。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>AjaxResult.data 为参数实体。</returns>
    [Authorize(Policy = "perm:system:config:query")]
    [HttpGet("{configId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long configId, CancellationToken cancellationToken)
    {
        var value = await service.FindByIdAsync(configId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(value));
    }

    /// <summary>按配置键名读取参数值，保留 Java 未配置时返回空字符串的行为。</summary>
    /// <param name="configKey">配置键名。</param>
    /// <param name="cancellationToken">Redis/MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为字符串配置值。</returns>
    [HttpGet("configKey/{configKey}")]
    public async Task<ActionResult<AjaxResult>> GetConfigKey(string configKey, CancellationToken cancellationToken)
    {
        var value = await service.GetValueByKeyAsync(configKey, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(value));
    }

    /// <summary>新增参数配置；键名冲突返回 Java 风格业务错误。</summary>
    /// <param name="config">参数配置请求体。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult，成功 data 为新主键。</returns>
    [Authorize(Policy = "perm:system:config:add")]
    [OperLog("参数管理", CarMonit.Domain.Monitoring.OperLogBusinessType.Insert, ExcludeParamNames = ["configValue"])]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] SysConfig config, CancellationToken cancellationToken)
    {
        try
        {
            config.CreateBy = User.Identity?.Name;
            var id = await service.CreateAsync(config, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(id));
        }
        catch (SysConfigConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>修改参数配置，唯一性检查排除当前主键。</summary>
    /// <param name="config">必须提供 configId 的完整配置模型。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:config:edit")]
    [OperLog("参数管理", CarMonit.Domain.Monitoring.OperLogBusinessType.Update, ExcludeParamNames = ["configValue"])]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] SysConfig config, CancellationToken cancellationToken)
    {
        try
        {
            config.UpdateBy = User.Identity?.Name;
            var updated = await service.UpdateAsync(config, cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error());
        }
        catch (SysConfigConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>批量删除参数；如果任一参数为内置 Y，整批拒绝。</summary>
    /// <param name="configIds">逗号分隔配置主键。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 删除结果。</returns>
    [Authorize(Policy = "perm:system:config:remove")]
    [OperLog("参数管理", CarMonit.Domain.Monitoring.OperLogBusinessType.Delete)]
    [HttpDelete("{configIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string configIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(configIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("参数主键不能为空。"));
        try
        {
            var count = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
            return Ok(count > 0 ? AjaxResult.Success() : AjaxResult.Error());
        }
        catch (SysConfigBuiltInException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>清理所有已知 sys_config Redis 缓存键。</summary>
    /// <param name="cancellationToken">缓存操作取消信号。</param>
    /// <returns>AjaxResult 成功响应。</returns>
    [Authorize(Policy = "perm:system:config:remove")]
    [OperLog("参数管理", CarMonit.Domain.Monitoring.OperLogBusinessType.Clean, SaveRequestData = false)]
    [HttpDelete("clearCache")]
    public async Task<ActionResult<AjaxResult>> ClearCache(CancellationToken cancellationToken)
    {
        await service.ClearCacheAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success());
    }

    private static IReadOnlyList<long> ParseIds(string input)
    {
        var ids = new List<long>();
        foreach (var token in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            ids.Add(id);
        }
        return ids.Distinct().ToArray();
    }

    private static string Csv(string? value)
    {
        var content = value ?? "";
        return "\"" + content.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
