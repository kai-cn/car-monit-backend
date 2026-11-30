/*
 * @description 定义与 Java SysUserOnlineService 对齐的在线会话查询与强制注销用例。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>通过 Java login_tokens Redis 键查看在线用户并强制撤销会话。</summary>
public interface IRuoYiOnlineSessionService
{
    /// <summary>按 IP 和用户名精确筛选当前有效的在线会话。</summary>
    /// <param name="ipaddr">客户端 IP；为空时不按 IP 过滤。</param>
    /// <param name="userName">登录用户名；为空时不按用户名过滤。</param>
    /// <param name="cancellationToken">Redis 枚举及读取取消信号。</param>
    /// <returns>按登录时间倒序排列的在线用户快照，最大 5000 条。</returns>
    /// <exception cref="InvalidOperationException">Redis 未启用或会话扫描不可用时抛出。</exception>
    Task<IReadOnlyList<SysUserOnline>> QueryAsync(
        string? ipaddr,
        string? userName,
        CancellationToken cancellationToken = default);

    /// <summary>强制注销指定在线用户会话。</summary>
    /// <param name="tokenId">Java LoginUser.token / JWT login_user_key UUID。</param>
    /// <param name="cancellationToken">Redis 删除取消信号。</param>
    /// <returns>目标会话原本存在时 true；不存在时 false。</returns>
    /// <exception cref="ArgumentException">tokenId 不符合 fastUUID/UUID 格式时抛出。</exception>
    Task<bool> ForceLogoutAsync(string tokenId, CancellationToken cancellationToken = default);
}
