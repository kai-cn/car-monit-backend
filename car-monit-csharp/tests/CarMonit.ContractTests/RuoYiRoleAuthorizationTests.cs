/*
 * @description 验证 RuoYi role policy 的管理员通配与普通角色精确匹配。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Security.Claims;
using CarMonit.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using NUnit.Framework;
using Microsoft.Extensions.Options;

namespace CarMonit.ContractTests;

/// <summary>角色授权对照 Java PermissionService.hasRole。</summary>
[TestFixture]
public sealed class RuoYiRoleAuthorizationTests
{
    /// <summary>admin 角色可访问任意 roleKey。</summary>
    [Test]
    public async Task RoleHandler_AdminRoleMatchesEveryRole()
    {
        var context = CreateContext("admin", "another-role");
        await new RuoYiRoleAuthorizationHandler().HandleAsync(context);
        Assert.That(context.HasSucceeded, Is.True);
    }

    /// <summary>普通用户只匹配自己拥有的 roleKey。</summary>
    [Test]
    public async Task RoleHandler_RequiresExactRoleForNonAdmin()
    {
        var allowed = CreateContext("bigscreen", "bigscreen");
        var denied = CreateContext("bigscreen", "system:user:list");

        var handler = new RuoYiRoleAuthorizationHandler();
        await handler.HandleAsync(allowed);
        await handler.HandleAsync(denied);

        Assert.That(allowed.HasSucceeded, Is.True);
        Assert.That(denied.HasSucceeded, Is.False);
    }

    /// <summary>role: policy 名称会生成 RuoYi role requirement。</summary>
    [Test]
    public async Task PolicyProvider_CreatesRolePolicy()
    {
        var provider = new RuoYiPermissionPolicyProvider(Options.Create(new AuthorizationOptions()));
        var policy = await provider.GetPolicyAsync("role:bigscreen");

        Assert.That(policy, Is.Not.Null);
        Assert.That(policy!.Requirements, Has.Some.TypeOf<RuoYiRoleRequirement>());
    }

    private static AuthorizationHandlerContext CreateContext(string existingRole, string requiredRole)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Role, existingRole)], "test",
            ClaimTypes.Name, ClaimTypes.Role);
        var requirement = new RuoYiRoleRequirement(requiredRole);
        return new AuthorizationHandlerContext([requirement], new ClaimsPrincipal(identity), null);
    }
}
