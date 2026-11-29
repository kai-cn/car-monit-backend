/*
 * @description 定义 RuoYi 登录签发和凭据会话操作。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>执行与 Java SysLoginService/TokenService 对应的登录业务。</summary>
public interface IRuoYiLoginService
{
    /// <summary>验证密码、验证码和账号状态，并创建 Java 可复用的 JWT/Redis LoginUser 会话。</summary>
    /// <param name="username">登录名。</param>
    /// <param name="password">明文密码；仅在当前请求内用于 BCrypt 验证。</param>
    /// <param name="captchaCode">验证码；空值时与 Java 一样跳过验证码校验。</param>
    /// <param name="captchaUuid">验证码 Redis key 后缀。</param>
    /// <param name="cancellationToken">登录操作取消信号。</param>
    /// <returns>可由原 Java 和 C# 服务共同验证的 compact JWT。</returns>
    /// <exception cref="InvalidOperationException">账号、验证码、密码或依赖配置校验失败时抛出；消息可展示给用户。</exception>
    Task<string> LoginAsync(string username, string password, string? captchaCode, string? captchaUuid,
        CancellationToken cancellationToken = default);
}
