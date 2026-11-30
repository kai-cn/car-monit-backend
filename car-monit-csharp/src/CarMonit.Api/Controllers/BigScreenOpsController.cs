/*
 * @description 迁移 Java BigScreenOpsController 的链路指标与灰度开关管理接口。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Infrastructure.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>大屏与交通 API 查询链路的观测和运行期开关管理。</summary>
/// <param name="metrics">进程内计数器/瞬时值注册表。</param>
/// <param name="switches">Redis 全局覆盖与租户灰度服务。</param>
[ApiController]
[Authorize(Policy = "perm:monitor:server:list")]
[Route("/monitor/bigscreen")]
public sealed class BigScreenOpsController(
    MetricsRegistry metrics,
    IFeatureSwitchService switches) : ControllerBase
{
    private const string ExportApprovalPermission = "manager:bigscreen:exportApprove";

    /// <summary>读取请求超时、上游错误、缓存命中率、导出积压及电路状态。</summary>
    /// <param name="cancellationToken">指标读取取消信号。</param>
    /// <returns>与 Java BigScreenOpsController.metrics 同名的 JSON 键。</returns>
    [HttpGet("metrics")]
    public IActionResult Metrics(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var timeoutRate = Ratio(metrics.Counter("api.timeout"), metrics.Counter("api.request"));
        var errorRate = Ratio(metrics.Counter("api.upstream_error"), metrics.Counter("api.request"));
        var l1 = metrics.Counter("cache.hit.L1");
        var l2 = metrics.Counter("cache.hit.L2");
        var stale = metrics.Counter("cache.hit.STALE");
        var miss = metrics.Counter("cache.hit.MISS");
        var hitTotal = l1 + l2 + stale + miss;
        var cacheHitRate = hitTotal <= 0 ? 0d : Round((double)(l1 + l2 + stale) / hitTotal);
        var result = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["counters"] = metrics.Counters(),
            ["gauges"] = metrics.Gauges(),
            ["apiTimeoutRate"] = timeoutRate,
            ["apiErrorRate"] = errorRate,
            ["cacheHitRate"] = cacheHitRate,
            ["exportBacklog"] = metrics.Gauge("export.active"),
            // NOTE: 尚未迁移 Java ResilientApiExecutor；明确标记 UNMANAGED，不伪装为 CLOSED。
            ["circuitState"] = "UNMANAGED",
            ["circuitScenarios"] = new Dictionary<string, string>()
        };
        return Ok(AjaxResult.Success(result));
    }

    /// <summary>读取当前有效开关、默认值和 Redis 租户灰度规则。</summary>
    [HttpGet("switches")]
    public async Task<ActionResult<AjaxResult>> Switches(CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("ruoyi:tenant_id")?.Value;
        var result = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["effective"] = await switches.GetSnapshotAsync(tenantId, cancellationToken).ConfigureAwait(false),
            ["defaults"] = switches.GetDefaults(),
            ["gray"] = await switches.GetGraySnapshotAsync(cancellationToken).ConfigureAwait(false)
        };
        return Ok(AjaxResult.Success(result));
    }

    /// <summary>设置租户白名单/百分比灰度；百分比范围限制在 0–100。</summary>
    [HttpPost("gray/{name}")]
    public async Task<ActionResult<AjaxResult>> OverrideGray(
        string name, [FromQuery] int percent = 100, [FromQuery] string? tenants = null,
        CancellationToken cancellationToken = default)
    {
        EnsureCanChangeSecuritySwitch(name);
        await switches.OverrideGrayAsync(name, percent, tenants, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(await switches.GetSnapshotAsync(
            User.FindFirst("ruoyi:tenant_id")?.Value, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>清除指定开关的租户灰度配置。</summary>
    [HttpDelete("gray/{name}")]
    public async Task<ActionResult<AjaxResult>> ClearGray(string name, CancellationToken cancellationToken)
    {
        EnsureCanChangeSecuritySwitch(name);
        await switches.ClearGrayAsync(name, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(await switches.GetSnapshotAsync(
            User.FindFirst("ruoyi:tenant_id")?.Value, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>设置指定开关的全局 on/off Redis 覆盖。</summary>
    [HttpPost("switches/{name}")]
    public async Task<ActionResult<AjaxResult>> Override(
        string name, [FromQuery] bool enabled, CancellationToken cancellationToken)
    {
        EnsureCanChangeSecuritySwitch(name);
        await switches.OverrideAsync(name, enabled, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(await switches.GetSnapshotAsync(
            User.FindFirst("ruoyi:tenant_id")?.Value, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>清除指定开关全局覆盖，恢复灰度规则或配置默认值。</summary>
    [HttpDelete("switches/{name}")]
    public async Task<ActionResult<AjaxResult>> Clear(string name, CancellationToken cancellationToken)
    {
        EnsureCanChangeSecuritySwitch(name);
        await switches.ClearOverrideAsync(name, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(await switches.GetSnapshotAsync(
            User.FindFirst("ruoyi:tenant_id")?.Value, cancellationToken).ConfigureAwait(false)));
    }

    private void EnsureCanChangeSecuritySwitch(string name)
    {
        if (name.Equals("export-approval", StringComparison.OrdinalIgnoreCase) &&
            !User.FindAll("ruoyi:permission").Any(claim =>
                claim.Value == ExportApprovalPermission || claim.Value == "*:*:*"))
        {
            throw new UnauthorizedAccessException(
                "修改 export-approval 需要 manager:bigscreen:exportApprove 权限。");
        }
    }

    private static double Ratio(long numerator, long denominator) =>
        denominator <= 0 ? 0d : Round((double)numerator / denominator);

    private static double Round(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
