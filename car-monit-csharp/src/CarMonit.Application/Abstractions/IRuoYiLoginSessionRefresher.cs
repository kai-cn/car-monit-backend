/*
 * @description 定义在角色权限变更后刷新当前登录会话 Redis LoginUser 的应用服务端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>将最新数据库用户角色/菜单权限同步到当前登录会话。</summary>
public interface IRuoYiLoginSessionRefresher
{
    /// <summary>刷新当前用户的 LoginUser JSON，并保持原会话剩余时间。</summary>
    /// <param name="sessionUuid">当前 JWT 的 login_user_key 会话 UUID。</param>
    /// <param name="userId">当前登录用户主键。</param>
    /// <param name="userName">当前登录名。</param>
    /// <param name="cancellationToken">Redis/数据库查询取消信号。</param>
    /// <returns>Redis 原子更新成功时 true；会话已注销或身份不匹配时 false。</returns>
    /// <remarks>保留 Fastjson @type 和原始未知属性，使用 Redis compare-and-set 避免并发注销导致会话复活。</remarks>
    Task<bool> RefreshCurrentSessionAsync(
        string sessionUuid,
        string userId,
        string userName,
        CancellationToken cancellationToken = default);
}
