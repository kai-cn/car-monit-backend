/*
 * @description 验证 SysProfile 的密码保护、角色/岗位组返回和身份绑定规则。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
using CarMonit.Api.Controllers;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>个人资料迁移契约与服务测试。</summary>
[TestFixture]
public sealed class SysProfileMigrationTests
{
    /// <summary>个人资料只返回用户业务字段，不回传 BCrypt 散列，并提供 Java 角色/岗位组。</summary>
    [Test]
    public async Task GetProfile_RemovesPasswordAndReturnsGroupLabels()
    {
        var hash = BCrypt.Net.BCrypt.HashPassword("Abcdef1!");
        var service = CreateService(new FakeUsers(CreateRecord(hash)), new FakeProfiles(), new FakeSessionRefresher());

        var profile = await service.GetAsync("100", "profile-user");

        Assert.That(profile, Is.Not.Null);
        Assert.That(profile!.Value.User.ContainsKey("password"), Is.False);
        Assert.That(profile.Value.User["nickName"], Is.EqualTo("个人资料用户"));
        Assert.That(profile.Value.RoleGroup, Is.EqualTo("部门管理员"));
        Assert.That(profile.Value.PostGroup, Is.EqualTo("驾驶员,调度员"));
    }

    /// <summary>改密会验证旧密码、复用 Java 密码规则并刷新当前 LoginUser 会话。</summary>
    [Test]
    public async Task UpdatePassword_VerifiesOldPasswordAndRefreshesCurrentSession()
    {
        var oldHash = BCrypt.Net.BCrypt.HashPassword("Oldpass1!");
        var users = new FakeUsers(CreateRecord(oldHash));
        var profiles = new FakeProfiles();
        var sessions = new FakeSessionRefresher();
        var service = CreateService(users, profiles, sessions);

        var updated = await service.UpdatePasswordAsync(
            "100", "profile-user", "e4216a18-461a-46e0-8f2e-f7c86b13b8c2",
            new SysUserProfilePasswordChange { OldPassword = "Oldpass1!", NewPassword = "Newpass2!" });

        Assert.That(updated, Is.True);
        Assert.That(BCrypt.Net.BCrypt.Verify("Newpass2!", profiles.PasswordHash), Is.True);
        Assert.That(sessions.RefreshCount, Is.EqualTo(1));
    }

    /// <summary>错误旧密码、重复密码和弱密码均不会更新数据库或刷新 Redis。</summary>
    [Test]
    public void UpdatePassword_RejectsInvalidOldSameAndWeakPasswords()
    {
        var oldHash = BCrypt.Net.BCrypt.HashPassword("Oldpass1!");
        var profiles = new FakeProfiles();
        var sessions = new FakeSessionRefresher();
        var service = CreateService(new FakeUsers(CreateRecord(oldHash)), profiles, sessions);

        Assert.ThrowsAsync<SysUserProfilePasswordException>(async () =>
            await service.UpdatePasswordAsync("100", "profile-user", "session",
                new SysUserProfilePasswordChange { OldPassword = "Wrong1!pass", NewPassword = "Newpass2!" }));
        Assert.ThrowsAsync<SysUserProfilePasswordException>(async () =>
            await service.UpdatePasswordAsync("100", "profile-user", "session",
                new SysUserProfilePasswordChange { OldPassword = "Oldpass1!", NewPassword = "Oldpass1!" }));
        Assert.ThrowsAsync<SysUserProfilePasswordException>(async () =>
            await service.UpdatePasswordAsync("100", "profile-user", "session",
                new SysUserProfilePasswordChange { OldPassword = "Oldpass1!", NewPassword = "weak" }));

        Assert.That(profiles.PasswordHash, Is.Null);
        Assert.That(sessions.RefreshCount, Is.EqualTo(0));
    }

    /// <summary>个人资料路由要求认证，改密按 Java updatePwd 路由使用 QueryString 参数。</summary>
    [Test]
    public void ProfileRoutes_RequireAuthenticationAndPreserveJavaPath()
    {
        var type = typeof(SysProfileController);
        Assert.That(type.GetCustomAttributes(typeof(AuthorizeAttribute), true), Is.Not.Empty);
        var get = type.GetMethod(nameof(SysProfileController.Profile))!;
        Assert.That(get.GetCustomAttributes(typeof(HttpGetAttribute), true), Is.Not.Empty);
        var updatePwd = type.GetMethod(nameof(SysProfileController.UpdatePassword))!;
        Assert.That(updatePwd.GetCustomAttributes(typeof(HttpPutAttribute), true), Is.Not.Empty);
        Assert.That(updatePwd.GetCustomAttributes(typeof(HttpPutAttribute), true)
            .Cast<HttpPutAttribute>().Single().Template, Is.EqualTo("updatePwd"));
    }

    private static SysUserProfileService CreateService(
        FakeUsers users, FakeProfiles profiles, FakeSessionRefresher sessions) =>
        new(users, profiles, sessions, NullLogger<SysUserProfileService>.Instance);

    private static RuoYiLoginUserRecord CreateRecord(string hash) =>
        new("100", "profile-user", hash, "0", "0",
            [new RuoYiLoginRoleRecord("2", "部门管理员", "deptAdmin", "2", "4", "0", "0")],
            new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, object?>
            {
                ["@type"] = "com.ruoyi.common.core.domain.entity.SysUser",
                ["userId"] = 100L,
                ["userName"] = "profile-user",
                ["nickName"] = "个人资料用户",
                ["password"] = hash
            });

    private sealed class FakeUsers(RuoYiLoginUserRecord record) : IRuoYiLoginUserRepository
    {
        public Task<RuoYiLoginUserRecord?> FindByUserNameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult<RuoYiLoginUserRecord?>(username == record.UserName ? record : null);

        public Task<IReadOnlyList<RuoYiMenuRecord>> GetRouterMenusAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RuoYiMenuRecord>>([]);
    }

    private sealed class FakeProfiles : ISysUserProfileRepository
    {
        public string? PasswordHash { get; private set; }
        public Task<IReadOnlyList<string>> FindPostNamesAsync(long userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(["驾驶员", "调度员"]);
        public Task<bool> UpdateProfileAsync(long userId, SysUserProfileUpdate update, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
        public Task<bool> UpdatePasswordAsync(long userId, string userName, string passwordHash, CancellationToken cancellationToken = default)
        {
            PasswordHash = passwordHash;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeSessionRefresher : IRuoYiLoginSessionRefresher
    {
        public int RefreshCount { get; private set; }
        public Task<bool> RefreshCurrentSessionAsync(string sessionUuid, string userId, string userName,
            CancellationToken cancellationToken = default)
        {
            RefreshCount++;
            return Task.FromResult(true);
        }
    }
}
