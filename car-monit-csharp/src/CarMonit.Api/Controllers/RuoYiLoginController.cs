/*
 * @description 暴露与 Java SysLoginController 兼容的 login/getInfo/logout 接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Contracts;
using CarMonit.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>RuoYi 登录、用户身份信息和注销接口。</summary>
/// <param name="loginService">登录验证与 Java session 签发服务。</param>
/// <param name="sessionStore">读取当前会话并执行注销。</param>
/// <param name="userRepository">从后台 MySQL 加载用户菜单树。</param>
/// <param name="audit">异步记录登录和注销审计。</param>
[ApiController]
public sealed class RuoYiLoginController(
    IRuoYiLoginService loginService,
    IRuoYiSessionStore sessionStore,
    IRuoYiLoginUserRepository userRepository,
    IRuoYiLoginAudit audit) : ControllerBase
{
    /// <summary>验证用户名/密码并返回 Java 兼容 JWT。</summary>
    /// <param name="request">登录名、密码、验证码和验证码 UUID。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>AjaxResult，成功时 token 字段包含 JWT。</returns>
    [AllowAnonymous]
    [HttpPost("/login")]
    public async Task<ActionResult<AjaxResult>> Login(
        [FromBody] LoginBody request, CancellationToken cancellationToken)
    {
        try
        {
            var token = await loginService.LoginAsync(
                request.Username ?? "", request.Password ?? "", request.Code, request.Uuid,
                cancellationToken).ConfigureAwait(false);
            var result = AjaxResult.Success();
            result["token"] = token;
            return Ok(result);
        }
        catch (RuoYiLoginException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>返回当前用户、角色、菜单权限及 Java 前端标志字段。</summary>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>AjaxResult，data 字段不使用包装以保持 RuoYi 原接口结构。</returns>
    [Authorize]
    [HttpGet("/getInfo")]
    public async Task<ActionResult<AjaxResult>> GetInfo(CancellationToken cancellationToken)
    {
        var sessionUuid = User.FindFirst("ruoyi:session_uuid")?.Value;
        if (string.IsNullOrWhiteSpace(sessionUuid))
        {
            return Unauthorized(AjaxResult.Error(401, "身份认证失败，请重新登录。"));
        }

        var json = await sessionStore.GetAsync(sessionUuid, cancellationToken).ConfigureAwait(false);
        if (json is null)
        {
            return Unauthorized(AjaxResult.Error(401, "登录会话已失效，请重新登录。"));
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("user", out var user))
        {
            return Unauthorized(AjaxResult.Error(401, "登录用户信息不完整，请重新登录。"));
        }

        var roleKeys = new List<string>();
        if (string.Equals(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, "1", StringComparison.Ordinal))
        {
            // Java SysPermissionService.getRolePermission 对超级管理员仅返回 admin。
            roleKeys.Add("admin");
        }
        if (roleKeys.Count == 0 && user.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array)
        {
            foreach (var role in roles.EnumerateArray())
            {
                if (role.TryGetProperty("roleKey", out var key) &&
                    key.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(key.GetString()))
                {
                    roleKeys.Add(key.GetString()!);
                }
            }
        }

        if (root.TryGetProperty("permissions", out var permissions) &&
            permissions.ValueKind == JsonValueKind.Array)
        {
            var permissionValues = permissions.EnumerateArray()
                .Where(value => value.ValueKind == JsonValueKind.String)
                .Select(value => value.GetString()!)
                .ToArray();
            var result = AjaxResult.Success();
            // Java SysUser.getPassword() 带有 JsonIgnore；不允许把 Redis LoginUser 中的 BCrypt hash 回传前端。
            var safeUser = JsonNode.Parse(user.GetRawText()) as JsonObject;
            safeUser?.Remove("password");
            if (safeUser is not null)
            {
                safeUser["params"] = new JsonObject { ["@type"] = "java.util.HashMap" };
                if (safeUser["dept"] is JsonObject department)
                {
                    department["params"] = new JsonObject { ["@type"] = "java.util.HashMap" };
                }
                if (safeUser["roles"] is JsonArray nestedRoles)
                {
                    foreach (var nestedRole in nestedRoles.OfType<JsonObject>())
                    {
                        nestedRole["params"] = new JsonObject { ["@type"] = "java.util.HashMap" };
                    }
                }
            }
            result["user"] = safeUser;
            result["roles"] = roleKeys;
            result["permissions"] = permissionValues;
            result["pjFlag"] = 0;
            result["overdue"] = false;
            return Ok(result);
        }

        return Unauthorized(AjaxResult.Error(401, "登录权限信息不完整，请重新登录。"));
    }

    /// <summary>获取当前用户的动态前端路由，兼容 Java SysLoginController.getRouters。</summary>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>AjaxResult.data 为 RouterVo 风格路由树。</returns>
    [Authorize]
    [HttpGet("/getRouters")]
    public async Task<ActionResult<AjaxResult>> GetRouters(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(AjaxResult.Error(401, "身份认证失败，请重新登录。"));
        }

        var menus = await userRepository.GetRouterMenusAsync(userId, cancellationToken)
            .ConfigureAwait(false);
        var routes = RuoYiMenuRouterBuilder.Build(menus);
        return Ok(AjaxResult.Success(routes));
    }

    /// <summary>注销当前 Redis LoginUser 会话，使该 JWT 后续请求失败。</summary>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>RuoYi AjaxResult 成功响应。</returns>
    [Authorize]
    [HttpPost("/logout")]
    public async Task<ActionResult<AjaxResult>> Logout(CancellationToken cancellationToken)
    {
        var sessionUuid = User.FindFirst("ruoyi:session_uuid")?.Value;
        if (!string.IsNullOrWhiteSpace(sessionUuid))
        {
            await sessionStore.DeleteAsync(sessionUuid, cancellationToken).ConfigureAwait(false);
        }
        var username = User.Identity?.Name ?? "";
        await audit.RecordAsync(username, "Logout", "user.logout.success", cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success("退出成功"));
    }
}

/// <summary>Java RuoYi POST /login 请求字段。</summary>
public sealed class LoginBody
{
    /// <summary>用户名。</summary>
    public string? Username { get; init; }
    /// <summary>密码。</summary>
    public string? Password { get; init; }
    /// <summary>可选验证码；Java 仅在非空时校验。</summary>
    public string? Code { get; init; }
    /// <summary>验证码 UUID。</summary>
    public string? Uuid { get; init; } = "";
}
