/*
 * @description 配置 Java SysPasswordService 的密码重试阈值与锁定时长。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Infrastructure.Security;

/// <summary>RuoYi 登录失败次数和锁定时间配置。</summary>
public sealed class RuoYiLoginOptions
{
    /// <summary>对应 application.yml 的 user.password 配置节。</summary>
    public const string SectionName = "User:Password";

    /// <summary>达到该错误次数后拒绝继续校验密码。</summary>
    /// <value>Java 默认值为 5。</value>
    public int MaxRetryCount { get; set; } = 5;

    /// <summary>连续密码错误计数的 Redis TTL。</summary>
    /// <value>Java 默认值为 10 分钟。</value>
    public int LockTimeMinutes { get; set; } = 10;
}
