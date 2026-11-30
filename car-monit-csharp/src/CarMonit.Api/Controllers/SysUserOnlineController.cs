/*
 * @description 迁移 Java SysUserOnlineController 的在线用户查询和强制注销接口。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Api.Filters;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>在线用户监控控制器。</summary>
/// <param name="service">Redis 登录会话枚举与强退服务。</param>
[ApiController]
[Authorize]
[Route("/monitor/online")]
public sealed class SysUserOnlineController(IRuoYiOnlineSessionService service) : ControllerBase
{
    /// <summary>读取当前 Redis 有效会话，并按 IP/用户名精确筛选。</summary>
    /// <param name="ipaddr">登录 IP；可选。</param>
    /// <param name="userName">用户名；可选。</param>
    /// <param name="cancellationToken">Redis 扫描取消信号。</param>
    /// <returns>RuoYi TableDataInfo；最多返回 5000 个有效会话。</returns>
    [Authorize(Policy = "perm:monitor:online:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] string? ipaddr,
        [FromQuery] string? userName,
        CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(ipaddr, userName, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(rows, rows.Count);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = rows.Count >= 5000 ? "查询成功（结果受在线会话安全上限限制）" : "查询成功";
        return Ok(result);
    }

    /// <summary>立即删除用户的 Java login_tokens 会话，使 JWT 在下一次请求时失效。</summary>
    /// <param name="tokenId">Java LoginUser.token / JWT login_user_key。</param>
    /// <param name="cancellationToken">Redis 删除取消信号。</param>
    /// <returns>AjaxResult 成功或目标会话不存在错误。</returns>
    [Authorize(Policy = "perm:monitor:online:forceLogout")]
    [OperLog("在线用户", CarMonit.Domain.Monitoring.OperLogBusinessType.Force)]
    [HttpDelete("{tokenId}")]
    public async Task<ActionResult<AjaxResult>> ForceLogout(
        string tokenId,
        CancellationToken cancellationToken)
    {
        var deleted = await service.ForceLogoutAsync(tokenId, cancellationToken).ConfigureAwait(false);
        return Ok(deleted ? AjaxResult.Success() : AjaxResult.Error("在线会话不存在或已注销。"));
    }
}
