/*
 * @description 迁移 Java CacheController 的 GET /monitor/cache Redis 运行监控接口。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>Redis INFO、DBSIZE 与命令统计监控控制器。</summary>
/// <param name="service">Redis 缓存监控服务。</param>
[ApiController]
[Authorize(Policy = "perm:monitor:cache:list")]
[Route("/monitor/cache")]
public sealed class CacheMonitorController(IRedisCacheMonitorService service) : ControllerBase
{
    /// <summary>返回 Redis INFO、当前逻辑库键数及 commandstats 调用次数。</summary>
    /// <param name="cancellationToken">Redis 请求取消信号。</param>
    /// <returns>RuoYi AjaxResult；Redis 未启用/不可达返回 HTTP 503。</returns>
    [HttpGet]
    public async Task<ActionResult<AjaxResult>> GetInfo(CancellationToken cancellationToken)
    {
        try
        {
            var snapshot = await service.GetInfoAsync(cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(snapshot));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                AjaxResult.Error(StatusCodes.Status503ServiceUnavailable, exception.Message));
        }
    }
}
