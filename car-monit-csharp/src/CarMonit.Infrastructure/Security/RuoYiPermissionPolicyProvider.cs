/*
 * @description 将 perm:{permission} policy 名称转换为 RuoYi 菜单权限策略。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>为 ASP.NET Core 动态生成 RuoYi 菜单权限 policy。</summary>
/// <param name="options">默认 authorization policy 配置。</param>
public sealed class RuoYiPermissionPolicyProvider(
    IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    /// <inheritdoc/>
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        const string prefix = "perm:";
        if (!policyName.StartsWith(prefix, StringComparison.Ordinal))
        {
            return base.GetPolicyAsync(policyName);
        }

        var permission = policyName[prefix.Length..];
        if (string.IsNullOrWhiteSpace(permission))
        {
            return Task.FromResult<AuthorizationPolicy?>(null);
        }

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

        var policy = new AuthorizationPolicyBuilder("RuoYiJwt")
            .RequireAuthenticatedUser()
            .AddRequirements(new RuoYiPermissionRequirement(permission))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}
