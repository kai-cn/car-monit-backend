/*
 * @description 验证登录服务的 BCrypt、验证码一次性消费、重试锁定与 Java Redis Session 签发。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Text;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Security;
using CarMonit.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 Java SysLoginService 核心用例，依赖通过替身隔离。</summary>
[TestFixture]
public sealed class RuoYiLoginServiceTests
{
    private const string Username = "migration-test";
    private const string ValidPassword = "Abcdef1!";
    private static readonly string Secret = Convert.ToBase64String(
        Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"));

    /// <summary>成功登录时生成 Java HS512 token 和 Fastjson 风格 LoginUser 会话。</summary>
    [Test]
    public async Task LoginAsync_CreatesJavaCompatibleSessionAndClearsFailures()
    {
        var repository = new FakeRepository(CreateUser());
        var state = new FakeLoginState();
        state.Failures = 2;
        var sessions = new FakeSessionStore();
        var service = CreateService(repository, state, sessions);

        var token = await service.LoginAsync(Username, ValidPassword, null, null);

        Assert.That(RuoYiJwtTokenValidator.TryValidate(token, Secret, out var uuid), Is.True);
        Assert.That(sessions.CreatedUuid, Is.EqualTo(uuid));
        Assert.That(sessions.CreatedTtl, Is.EqualTo(TimeSpan.FromMinutes(120)));
        Assert.That(state.ResetCount, Is.EqualTo(1));
        Assert.That(JsonDocument.Parse(sessions.Json!).RootElement.GetProperty("@type").GetString(),
            Is.EqualTo("com.ruoyi.common.core.domain.model.LoginUser"));
        Assert.That(JsonDocument.Parse(sessions.Json!).RootElement.GetProperty("permissions")
            .EnumerateArray().Any(x => x.GetString() == "manager:bigscreen:list"), Is.True);
        Assert.That(state.CaptchaConsumeCount, Is.EqualTo(0));
    }

    /// <summary>错误 BCrypt 密码增加 Redis 次数，达到阈值后在再次验证前锁定。</summary>
    [Test]
    public void LoginAsync_IncrementsFailureAndLocksAtConfiguredThreshold()
    {
        var repository = new FakeRepository(CreateUser());
        var state = new FakeLoginState();
        var service = CreateService(repository, state, new FakeSessionStore());

        Assert.ThrowsAsync<RuoYiLoginException>(async () =>
            await service.LoginAsync(Username, "WrongPass1!", null, null));
        Assert.That(state.IncrementCount, Is.EqualTo(1));

        state.Failures = 5;
        Assert.ThrowsAsync<RuoYiLoginException>(async () =>
            await service.LoginAsync(Username, ValidPassword, null, null));
        Assert.That(state.IncrementCount, Is.EqualTo(1));
    }

    /// <summary>验证码错误仍会先消费 Redis 键，不能由同一个 UUID 重放。</summary>
    [Test]
    public void LoginAsync_ConsumesCaptchaBeforeComparingIt()
    {
        var repository = new FakeRepository(CreateUser());
        var state = new FakeLoginState { Captcha = "AbCd" };
        var service = CreateService(repository, state, new FakeSessionStore());

        Assert.ThrowsAsync<RuoYiLoginException>(async () =>
            await service.LoginAsync(Username, ValidPassword, "wrong", "captcha-id"));

        Assert.That(state.CaptchaConsumeCount, Is.EqualTo(1));
        Assert.That(state.Captcha, Is.Null);
    }

    /// <summary>弱密码在查询账号前按 Java Controller 的复杂度规则被拒绝。</summary>
    [Test]
    public void LoginAsync_RejectsPasswordWithoutFourCharacterClasses()
    {
        var repository = new FakeRepository(CreateUser());
        var state = new FakeLoginState();
        var service = CreateService(repository, state, new FakeSessionStore());

        Assert.ThrowsAsync<RuoYiLoginException>(async () =>
            await service.LoginAsync(Username, "password", null, null));
        Assert.That(repository.QueryCount, Is.EqualTo(0));
    }

    private static RuoYiLoginService CreateService(
        FakeRepository repository, FakeLoginState state, FakeSessionStore sessions)
    {
        var authOptions = Options.Create(new RuoYiAuthenticationOptions
        {
            JwtSecret = Secret,
            ExpireMinutes = 120,
            RefreshThresholdMinutes = 20
        });
        var loginOptions = Options.Create(new RuoYiLoginOptions
        {
            MaxRetryCount = 5,
            LockTimeMinutes = 10
        });
        return new RuoYiLoginService(repository, state, sessions, authOptions, loginOptions,
            new HttpContextAccessor(), new FakeLoginAudit());
    }

    private static RuoYiLoginUserRecord CreateUser() =>
        new("100", Username, BCrypt.Net.BCrypt.HashPassword(ValidPassword), "0", "0",
            [new RuoYiLoginRoleRecord("5", "大屏管理员", "bigscreen", "1", "1", "0", "0")],
            new HashSet<string>(["manager:bigscreen:list"], StringComparer.Ordinal),
            new Dictionary<string, object?>
            {
                ["@type"] = "com.ruoyi.common.core.domain.entity.SysUser",
                ["userId"] = 100L,
                ["userName"] = Username,
                ["nickName"] = "迁移测试"
            });

    private sealed class FakeLoginAudit : IRuoYiLoginAudit
    {
        public List<(string Username, string Status, string Message)> Entries { get; } = [];
        public Task RecordAsync(string username, string status, string message, CancellationToken cancellationToken = default)
        {
            Entries.Add((username, status, message));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRepository(RuoYiLoginUserRecord? user) : IRuoYiLoginUserRepository
    {
        public int QueryCount { get; private set; }

        public Task<RuoYiLoginUserRecord?> FindByUserNameAsync(
            string username, CancellationToken cancellationToken = default)
        {
            QueryCount++;
            return Task.FromResult(user);
        }

        public Task<IReadOnlyList<RuoYiMenuRecord>> GetRouterMenusAsync(
            string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RuoYiMenuRecord>>([]);
    }

    private sealed class FakeLoginState : IRuoYiLoginStateStore
    {
        public string? Captcha { get; set; }
        public long Failures { get; set; }
        public int IncrementCount { get; private set; }
        public int ResetCount { get; private set; }
        public int CaptchaConsumeCount { get; private set; }

        public Task<bool> CreateCaptchaAsync(string uuid, string answer, TimeSpan ttl, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<string?> ConsumeCaptchaAsync(string uuid, CancellationToken cancellationToken = default)
        {
            CaptchaConsumeCount++;
            var value = Captcha;
            Captcha = null;
            return Task.FromResult(value);
        }

        public Task<long> GetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(Failures);

        public Task<long> IncrementPasswordFailureCountAsync(
            string username, TimeSpan ttl, CancellationToken cancellationToken = default)
        {
            IncrementCount++;
            return Task.FromResult(++Failures);
        }

        public Task ResetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default)
        {
            ResetCount++;
            Failures = 0;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSessionStore : IRuoYiSessionStore
    {
        public string? CreatedUuid { get; private set; }
        public string? Json { get; private set; }
        public TimeSpan CreatedTtl { get; private set; }

        public Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default) =>
            Task.FromResult(Json);

        public Task<bool> CreateAsync(string uuid, string json, TimeSpan ttl, CancellationToken cancellationToken = default)
        {
            CreatedUuid = uuid;
            Json = json;
            CreatedTtl = ttl;
            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(string uuid, CancellationToken cancellationToken = default) =>
            Task.FromResult(Json is not null);

        public Task<bool> TryRefreshAsync(string uuid, string expectedJson, string updatedJson,
            TimeSpan ttl, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
