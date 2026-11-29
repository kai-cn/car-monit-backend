/*
 * @description 迁移 Java SysLoginService/SysPasswordService/TokenService 登录主流程。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies BCrypt.Net-Next、System.Text.Json
 */
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>执行 BCrypt、验证码、Redis 锁定和 Java HS512 session 创建。</summary>
/// <param name="users">从后台业务 MySQL 读取登录用户、角色和权限的仓储。</param>
/// <param name="loginState">验证码和密码失败次数 Redis 状态存储。</param>
/// <param name="sessions">Java login_tokens Redis 会话存储。</param>
/// <param name="authenticationOptions">Java JWT 与会话期限配置。</param>
/// <param name="loginOptions">密码重试配置。</param>
/// <param name="httpContextAccessor">获取登录 IP 和 User-Agent。</param>
/// <param name="audit">异步写入 sys_logininfor 的审计队列。</param>
public sealed class RuoYiLoginService(
    IRuoYiLoginUserRepository users,
    IRuoYiLoginStateStore loginState,
    IRuoYiSessionStore sessions,
    IOptions<RuoYiAuthenticationOptions> authenticationOptions,
    IOptions<RuoYiLoginOptions> loginOptions,
    IHttpContextAccessor httpContextAccessor,
    IRuoYiLoginAudit audit) : IRuoYiLoginService
{
    private const string LoginUserType = "com.ruoyi.common.core.domain.model.LoginUser";
    private static readonly Regex PasswordPattern = new(
        "^(?![A-Za-z0-9]+$)(?![a-z0-9\\W]+$)(?![A-Za-z\\W]+$)(?![A-Z0-9\\W]+$)[a-zA-Z0-9\\W]{8,20}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly JsonSerializerOptions SessionJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = null
    };

    /// <inheritdoc/>
    public async Task<string> LoginAsync(
        string username, string password, string? captchaCode, string? captchaUuid,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(username);
        ArgumentNullException.ThrowIfNull(password);

        // Java Controller 只用 trim 后的密码做复杂度检查，真正的 BCrypt 匹配仍使用原始密码。
        if (!PasswordPattern.IsMatch(password.Trim()))
        {
            throw new RuoYiLoginException("对不起，密码长度8-20位且至少包含大写字母、小写字母、数字和特殊符号！");
        }

        if (!string.IsNullOrWhiteSpace(captchaCode))
        {
            if (string.IsNullOrWhiteSpace(captchaUuid))
            {
                await audit.RecordAsync(username, "Fail", "user.jcaptcha.expire", cancellationToken).ConfigureAwait(false);
                throw new RuoYiLoginException("验证码已失效。");
            }

            var expectedCaptcha = await loginState.ConsumeCaptchaAsync(captchaUuid, cancellationToken)
                .ConfigureAwait(false);
            if (expectedCaptcha is null)
            {
                await audit.RecordAsync(username, "Fail", "user.jcaptcha.expire", cancellationToken).ConfigureAwait(false);
                throw new RuoYiLoginException("验证码已失效。");
            }
            if (!string.Equals(captchaCode, expectedCaptcha, StringComparison.OrdinalIgnoreCase))
            {
                await audit.RecordAsync(username, "Fail", "user.jcaptcha.error", cancellationToken).ConfigureAwait(false);
                throw new RuoYiLoginException("验证码错误。");
            }
        }

        var user = await users.FindByUserNameAsync(username, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            await audit.RecordAsync(username, "Fail", $"登录用户：{username} 不存在", cancellationToken).ConfigureAwait(false);
            throw new RuoYiLoginException($"登录用户：{username} 不存在");
        }
        if (user.DeleteFlag == "2")
        {
            await audit.RecordAsync(username, "Fail", $"对不起，您的账号：{username} 已被删除", cancellationToken).ConfigureAwait(false);
            throw new RuoYiLoginException($"对不起，您的账号：{username} 已被删除");
        }
        if (user.Status == "1")
        {
            await audit.RecordAsync(username, "Fail", $"对不起，您的账号：{username} 已停用", cancellationToken).ConfigureAwait(false);
            throw new RuoYiLoginException($"对不起，您的账号：{username} 已停用");
        }

        var loginSettings = loginOptions.Value;
        var currentFailures = await loginState.GetPasswordFailureCountAsync(username, cancellationToken)
            .ConfigureAwait(false);
        if (currentFailures >= loginSettings.MaxRetryCount)
        {
            var lockedMessage = $"密码输入错误次数超过 {loginSettings.MaxRetryCount} 次，账号锁定 {loginSettings.LockTimeMinutes} 分钟";
            await audit.RecordAsync(username, "Fail", lockedMessage, cancellationToken).ConfigureAwait(false);
            throw new RuoYiLoginException(
                lockedMessage);
        }

        bool passwordMatches;
        try
        {
            passwordMatches = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        }
        catch (Exception exception) when (exception is ArgumentException || exception.GetType().Name == "SaltParseException")
        {
            passwordMatches = false;
        }

        if (!passwordMatches)
        {
            await loginState.IncrementPasswordFailureCountAsync(
                username, TimeSpan.FromMinutes(loginSettings.LockTimeMinutes), cancellationToken)
                .ConfigureAwait(false);
            await audit.RecordAsync(username, "Fail", "user.password.not.match", cancellationToken).ConfigureAwait(false);
            throw new RuoYiLoginException("用户密码不正确");
        }

        await loginState.ResetPasswordFailureCountAsync(username, cancellationToken).ConfigureAwait(false);
        await audit.RecordAsync(username, "Success", "user.login.success", cancellationToken).ConfigureAwait(false);

        var auth = authenticationOptions.Value;
        var sessionUuid = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMinutes(auth.ExpireMinutes);
        var userAgent = httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString() ?? "";
        var remoteIp = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

        var session = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["@type"] = LoginUserType,
            ["token"] = sessionUuid,
            ["sessionId"] = Guid.NewGuid().ToString("N"),
            ["loginTime"] = now.ToUnixTimeMilliseconds(),
            ["expireTime"] = expires.ToUnixTimeMilliseconds(),
            ["ipaddr"] = remoteIp ?? "",
            ["loginLocation"] = "",
            ["browser"] = DetectBrowser(userAgent),
            ["os"] = DetectOperatingSystem(userAgent),
            ["permissions"] = user.Permissions.OrderBy(value => value, StringComparer.Ordinal).ToArray(),
            ["user"] = user.UserProperties
        };

        var json = JsonSerializer.Serialize(session, SessionJsonOptions);
        var token = RuoYiJwtTokenValidator.CreateToken(sessionUuid, auth.JwtSecret);
        var created = await sessions.CreateAsync(
            sessionUuid, json, TimeSpan.FromMinutes(auth.ExpireMinutes), cancellationToken)
            .ConfigureAwait(false);
        if (!created)
        {
            throw new InvalidOperationException("无法创建唯一的 RuoYi 登录会话，请重试。");
        }

        return token;
    }

    private static string DetectBrowser(string userAgent)
    {
        if (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase)) return "Edge";
        if (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)) return "Chrome";
        if (userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase)) return "Firefox";
        if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase)) return "Safari";
        if (userAgent.Contains("MSIE", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("Trident/", StringComparison.OrdinalIgnoreCase)) return "Internet Explorer";
        return "Unknown";
    }

    private static string DetectOperatingSystem(string userAgent)
    {
        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "Windows";
        if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)) return "Android";
        if (userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)) return "iOS";
        if (userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase)) return "Mac OS";
        if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase)) return "Linux";
        return "Unknown";
    }
}
