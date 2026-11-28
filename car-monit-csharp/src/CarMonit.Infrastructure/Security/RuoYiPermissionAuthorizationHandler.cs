/*
 * @description 将 Java @ss.hasPermi 权限值映射为 ASP.NET Core permission requirement。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace CarMonit.Infrastructure.Security;

/// <summary>Java RuoYi 菜单权限授权要求。</summary>
/// <param name="Permission">例如 manager:bigscreen:list。</param>
public sealed record RuoYiPermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>验证当前 LoginUser.permissions 是否包含指定权限或全局通配符。</summary>
public sealed class RuoYiPermissionAuthorizationHandler
    : AuthorizationHandler<RuoYiPermissionRequirement>
{
    /// <inheritdoc/>
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RuoYiPermissionRequirement requirement)
    {
        var allowed = context.User.FindAll("ruoyi:permission")
            .Any(claim => claim.Value == requirement.Permission || claim.Value == "*:*:*");

        if (allowed)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
