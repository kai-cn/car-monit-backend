/*
 * @description 将 perm:{permission} 与 role:{roleKey} policy 映射为 RuoYi 授权要求。
 * @author GPT-6
 * @date 2026-11-29
 */
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>为 ASP.NET Core 动态生成 RuoYi 菜单权限和角色 policy。</summary>
/// <param name="options">默认 authorization policy 配置。</param>
public sealed class RuoYiPermissionPolicyProvider(
    IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    /// <inheritdoc/>
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        const string rolePrefix = "role:";
        if (policyName.StartsWith(rolePrefix, StringComparison.Ordinal))
        {
            var role = policyName[rolePrefix.Length..].Trim();
            if (string.IsNullOrWhiteSpace(role))
            {
                return Task.FromResult<AuthorizationPolicy?>(null);
            }

            var rolePolicy = new AuthorizationPolicyBuilder("RuoYiJwt")
                .RequireAuthenticatedUser()
                .AddRequirements(new RuoYiRoleRequirement(role))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(rolePolicy);
        }

        const string permissionPrefix = "perm:";
        if (!policyName.StartsWith(permissionPrefix, StringComparison.Ordinal))
        {
            return base.GetPolicyAsync(policyName);
        }

        var permission = policyName[permissionPrefix.Length..];
        if (string.IsNullOrWhiteSpace(permission))
        {
            return Task.FromResult<AuthorizationPolicy?>(null);
        }

        var policy = new AuthorizationPolicyBuilder("RuoYiJwt")
            .RequireAuthenticatedUser()
            .AddRequirements(new RuoYiPermissionRequirement(permission))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}
