/*
 * @description 迁移 Java ServerController 的 GET /monitor/server 主机资源监控接口。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>服务器资源监控 HTTP 控制器。</summary>
/// <param name="service">跨平台主机资源采集服务。</param>
[ApiController]
[Authorize(Policy = "perm:monitor:server:list")]
[Route("/monitor/server")]
public sealed class ServerMonitorController(IServerMonitorService service) : ControllerBase
{
    /// <summary>返回 CPU、内存、运行时、操作系统及磁盘资源。</summary>
    /// <param name="cancellationToken">请求取消令牌。</param>
    /// <returns>RuoYi AjaxResult，data 结构与 Java Server 顶层字段兼容。</returns>
    [HttpGet]
    public async Task<ActionResult<AjaxResult>> GetInfo(CancellationToken cancellationToken)
    {
        var snapshot = await service.GetInfoAsync(cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(snapshot));
    }
}
