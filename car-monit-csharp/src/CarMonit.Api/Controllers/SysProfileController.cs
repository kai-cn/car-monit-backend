/*
 * @description 迁移 Java SysProfileController 的当前用户资料读取、修改和密码更新接口。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>当前登录用户个人资料入口，对应 Java /system/user/profile。</summary>
/// <param name="service">资料读取、唯一性校验、密码校验和当前 Redis 会话刷新服务。</param>
[ApiController]
[Authorize]
[Route("/system/user/profile")]
public sealed class SysProfileController(ISysUserProfileService service) : ControllerBase
{
    /// <summary>读取当前用户的脱敏资料、角色组和岗位组。</summary>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为用户资料，roleGroup/postGroup 为展示字段。</returns>
    [HttpGet]
    public async Task<ActionResult<AjaxResult>> Profile(CancellationToken cancellationToken)
    {
        var profile = await service.GetAsync(GetUserId(), GetUserName(), cancellationToken).ConfigureAwait(false);
        if (profile is null) return Ok(AjaxResult.Error("当前登录用户不存在或已停用。"));
        var result = AjaxResult.Success(profile.Value.User);
        result["roleGroup"] = profile.Value.RoleGroup;
        result["postGroup"] = profile.Value.PostGroup;
        return Ok(result);
    }

    /// <summary>修改当前用户昵称、手机号、邮箱或性别；不允许请求体选择其他 userId。</summary>
    /// <param name="update">仅包含可编辑个人资料字段的请求对象。</param>
    /// <param name="cancellationToken">MySQL 事务和 Redis 会话刷新取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    /// <remarks>
    /// 异常机制：手机号/邮箱冲突和字段校验错误转为 AjaxResult；数据库异常和取消传播。
    /// 副作用：更新当前 sys_user 的指定资料字段，随后 compare-and-set 刷新当前 Redis LoginUser JSON。
    /// </remarks>
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> UpdateProfile(
        [FromBody] SysUserProfileUpdate update, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await service.UpdateAsync(
                GetUserId(), GetUserName(), GetSessionUuid(), update, cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("修改个人信息异常，请联系管理员。"));
        }
        catch (SysUserProfileConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>验证旧密码后修改当前用户密码；参数沿用 Java QueryString 绑定方式。</summary>
    /// <param name="oldPassword">当前明文密码，仅用于 BCrypt 校验。</param>
    /// <param name="newPassword">新明文密码，仅用于复杂度检查和 BCrypt 编码。</param>
    /// <param name="cancellationToken">MySQL 更新和 Redis 会话刷新取消信号。</param>
    /// <returns>AjaxResult 业务状态，不回传密码或散列。</returns>
    [HttpPut("updatePwd")]
    public async Task<ActionResult<AjaxResult>> UpdatePassword(
        [FromQuery(Name = "oldPassword")] string oldPassword,
        [FromQuery(Name = "newPassword")] string newPassword,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await service.UpdatePasswordAsync(
                GetUserId(), GetUserName(), GetSessionUuid(),
                new SysUserProfilePasswordChange { OldPassword = oldPassword, NewPassword = newPassword },
                cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("修改密码异常，请联系管理员。"));
        }
        catch (SysUserProfilePasswordException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    private string GetUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("登录会话缺少 userId。");
        return userId;
    }

    private string GetUserName() =>
        User.Identity?.Name is { Length: > 0 } userName
            ? userName
            : throw new UnauthorizedAccessException("登录会话缺少 userName。");

    private string GetSessionUuid() =>
        User.FindFirst("ruoyi:session_uuid")?.Value is { Length: > 0 } uuid
            ? uuid
            : throw new UnauthorizedAccessException("登录会话缺少 session UUID。");
}
