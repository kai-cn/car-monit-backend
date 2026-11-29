/*
 * @description 定义与 Java AsyncFactory.recordLogininfor 对应的异步登录审计端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>只记录登录身份和结果，不接收密码、验证码或 JWT 等凭据。</summary>
public interface IRuoYiLoginAudit
{
    /// <summary>异步排队记录一次登录或注销事件。</summary>
    /// <param name="username">登录名。</param>
    /// <param name="status">Success、Fail、Logout 或 Register。</param>
    /// <param name="message">经过脱敏的事件描述。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>事件成功入队或队列已满时完成；后台数据库写入不阻塞登录响应。</returns>
    Task RecordAsync(string username, string status, string message,
        CancellationToken cancellationToken = default);
}
