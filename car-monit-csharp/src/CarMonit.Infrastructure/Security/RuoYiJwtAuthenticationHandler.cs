/*
 * @description 使用 Java HS512 JWT + Redis Fastjson LoginUser 会话验证后台请求身份。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Security;

/// <summary>复现 Java TokenService JWT wrapper 与 Redis LoginUser session 验证。</summary>
/// <param name="options">认证 scheme 配置。</param>
/// <param name="logger">安全事件日志记录器。</param>
/// <param name="encoder">URL 编码器。</param>
/// <param name="authenticationOptions">Java token.secret/header/expiry 配置。</param>
/// <param name="sessionStore">Java login_tokens:{uuid} Redis 会话存储。</param>
public sealed class RuoYiJwtAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<RuoYiAuthenticationOptions> authenticationOptions,
    IRuoYiSessionStore sessionStore)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string PermissionClaim = "ruoyi:permission";
    private const string SessionClaim = "ruoyi:session_uuid";
    private static readonly JsonSerializerOptions ErrorJsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private readonly RuoYiAuthenticationOptions _authentication = authenticationOptions.Value;

    /// <inheritdoc/>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers[_authentication.HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header))
        {
            return AuthenticateResult.NoResult();
        }

        var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? header["Bearer ".Length..].Trim()
            : header.Trim();

        if (!RuoYiJwtTokenValidator.TryValidate(
                token, _authentication.JwtSecret, out var sessionUuid))
        {
            Logger.LogWarning("拒绝无效 RuoYi JWT：请求路径 {RequestPath}", Request.Path);
            return AuthenticateResult.Fail("JWT 签名或 login_user_key 无效。");
        }

        try
        {
            var json = await sessionStore.GetAsync(sessionUuid, Context.RequestAborted)
                .ConfigureAwait(false);
            if (json is null || !RuoYiLoginSessionReader.TryRead(
                    json, sessionUuid, DateTimeOffset.UtcNow, out var session) || session is null)
            {
                Logger.LogWarning("RuoYi Redis 会话不存在或过期：请求路径 {RequestPath}", Request.Path);
                return AuthenticateResult.Fail("Redis 登录会话不存在或已过期。");
            }

            var remaining = DateTimeOffset.FromUnixTimeMilliseconds(session.ExpireTimeUnixMs) -
                            DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.FromMinutes(_authentication.RefreshThresholdMinutes))
            {
                if (!RuoYiLoginSessionReader.TryCreateRefreshedJson(
                        json, DateTimeOffset.UtcNow, _authentication.ExpireMinutes,
                        out var updatedJson, out _))
                {
                    return AuthenticateResult.Fail("无法续期 RuoYi 登录会话。");
                }

                var refreshed = await sessionStore.TryRefreshAsync(
                    sessionUuid, json, updatedJson,
                    TimeSpan.FromMinutes(_authentication.ExpireMinutes),
                    Context.RequestAborted).ConfigureAwait(false);

                if (!refreshed)
                {
                    // NOTE: 并发请求可能已完成续期；重新读取以区分并发刷新与已注销。
                    json = await sessionStore.GetAsync(sessionUuid, Context.RequestAborted)
                        .ConfigureAwait(false);
                    if (json is null || !RuoYiLoginSessionReader.TryRead(
                            json, sessionUuid, DateTimeOffset.UtcNow, out session) || session is null)
                    {
                        return AuthenticateResult.Fail("RuoYi 登录会话已被注销或过期。");
                    }
                }
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, session.UserId),
                new(ClaimTypes.Name, session.UserName),
                new(SessionClaim, session.SessionUuid)
            };
            AddClaim(claims, "ruoyi:nick_name", session.NickName);
            AddClaim(claims, "ruoyi:dept_id", session.DepartmentId);
            AddClaim(claims, "ruoyi:tenant_id", session.TenantId);
            AddClaim(claims, "ruoyi:eps_id", session.EpsId);
            AddClaim(claims, "ruoyi:org_code", session.OrgCode);
            AddClaim(claims, "ruoyi:dept_name", session.DepartmentName);
            foreach (var role in session.RoleAssignments)
            {
                claims.Add(new Claim(ClaimTypes.Role, role.RoleKey));
                claims.Add(new Claim(
                    "ruoyi:role_scope",
                    $"{role.RoleId}|{role.DataScope}"));
            }
            foreach (var permission in session.Permissions)
            {
                claims.Add(new Claim(PermissionClaim, permission));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name, ClaimTypes.Name, ClaimTypes.Role);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
            return AuthenticateResult.Success(ticket);
        }
        catch (OperationCanceledException) when (Context.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "RuoYi 会话存储不可用，拒绝请求：请求路径 {RequestPath}", Request.Path);
            return AuthenticateResult.Fail("会话服务暂不可用。");
        }
    }

    /// <inheritdoc/>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.ContentType = "application/json; charset=utf-8";
        await JsonSerializer.SerializeAsync(
            Response.Body,
            AjaxResult.Error(StatusCodes.Status401Unauthorized, "身份认证失败，请重新登录。"),
            ErrorJsonOptions,
            Context.RequestAborted).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        Response.ContentType = "application/json; charset=utf-8";
        await JsonSerializer.SerializeAsync(
            Response.Body,
            AjaxResult.Error(StatusCodes.Status403Forbidden, "没有访问该资源的权限。"),
            ErrorJsonOptions,
            Context.RequestAborted).ConfigureAwait(false);
    }

    private static void AddClaim(ICollection<Claim> claims, string type, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            claims.Add(new Claim(type, value));
        }
    }
}
