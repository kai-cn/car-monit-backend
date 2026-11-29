/*
 * @description 为 RuoYi role:{roleKey} 授权策略实现 hasRole 的管理员通配语义。
 * @author GPT-6
 * @date 2026-11-29
 */
using Microsoft.AspNetCore.Authorization;

namespace CarMonit.Infrastructure.Security;

/// <summary>RuoYi 角色策略要求。</summary>
/// <param name="Role">Java SysRole.roleKey。</param>
public sealed record RuoYiRoleRequirement(string Role) : IAuthorizationRequirement;

/// <summary>验证当前 Redis LoginUser.user.roles 是否包含所需角色。</summary>
public sealed class RuoYiRoleAuthorizationHandler : AuthorizationHandler<RuoYiRoleRequirement>
{
    /// <inheritdoc/>
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RuoYiRoleRequirement requirement)
    {
        var roles = context.User.FindAll(System.Security.Claims.ClaimTypes.Role)
            .Select(claim => claim.Value)
            .ToHashSet(StringComparer.Ordinal);
        if (roles.Contains("admin") || roles.Contains(requirement.Role.Trim()))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}
