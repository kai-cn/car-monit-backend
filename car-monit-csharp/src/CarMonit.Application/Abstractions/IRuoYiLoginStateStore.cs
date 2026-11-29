/*
 * @description 定义验证码一次性消费与密码失败计数的 Redis 状态端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>兼容 Java captcha_codes 与 pwd_err_cnt 两类 Redis 登录状态。</summary>
public interface IRuoYiLoginStateStore
{
    /// <summary>原子读取并删除验证码，确保同一验证码不能被并发重复使用。</summary>
    /// <param name="uuid">验证码请求 UUID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>验证码原文；键不存在时返回 null。</returns>
    Task<string?> ConsumeCaptchaAsync(string uuid, CancellationToken cancellationToken = default);

    /// <summary>按 Java Fastjson Redis serializer 保存验证码字符串，并设置短时 TTL。</summary>
    /// <param name="uuid">验证码 UUID。</param>
    /// <param name="answer">图片对应答案。</param>
    /// <param name="ttl">Java CAPTCHA_EXPIRATION，默认 2 分钟。</param>
    /// <param name="cancellationToken">Redis 操作取消信号。</param>
    /// <returns>Redis NX 创建成功时 true。</returns>
    Task<bool> CreateCaptchaAsync(string uuid, string answer, TimeSpan ttl,
        CancellationToken cancellationToken = default);

    /// <summary>读取指定用户名的连续密码失败次数。</summary>
    /// <param name="username">登录名。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>Redis 当前计数；键不存在时为 0。</returns>
    Task<long> GetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default);

    /// <summary>增加密码失败计数并刷新 Java lockTime 对应的 TTL。</summary>
    /// <param name="username">登录名。</param>
    /// <param name="ttl">Java user.password.lockTime 对应的锁定窗口。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>增加后的连续失败次数。</returns>
    Task<long> IncrementPasswordFailureCountAsync(string username, TimeSpan ttl,
        CancellationToken cancellationToken = default);

    /// <summary>密码验证成功后删除连续失败计数。</summary>
    /// <param name="username">登录名。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    Task ResetPasswordFailureCountAsync(string username, CancellationToken cancellationToken = default);
}
