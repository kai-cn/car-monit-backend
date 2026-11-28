/*
 * @description 读取与 Java TokenService 一致的 JWT header、HS512 secret 和会话续期策略。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Infrastructure.Security;

/// <summary>Java RuoYi JWT/Redis 会话认证配置。</summary>
public sealed class RuoYiAuthenticationOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "Authentication";

    /// <summary>Java token.secret / JWT_SECRET 原始 UTF-8 密钥。</summary>
    /// <value>必须由 Secret 或环境变量注入，不得提交实际值。</value>
    public string JwtSecret { get; set; } = "";

    /// <summary>读取 Java token.header 配置的 HTTP 请求头。</summary>
    /// <value>默认 Authorization。</value>
    public string HeaderName { get; set; } = "Authorization";

    /// <summary>Java TokenService 创建 Redis 登录会话时采用的有效分钟数。</summary>
    /// <value>仓库 application.yml 默认 120 分钟。</value>
    public int ExpireMinutes { get; set; } = 120;

    /// <summary>会话剩余时间少于该分钟数时触发 Java 兼容滑动续期。</summary>
    /// <value>仓库 Java TokenService 默认阈值 20 分钟。</value>
    public int RefreshThresholdMinutes { get; set; } = 20;
}
