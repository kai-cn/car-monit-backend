/*
 * @description 迁移 Java SysRoleController 更新后刷新当前用户 Redis LoginUser 的权限缓存行为。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Security;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>同步当前登录会话的菜单权限和 SysUser 属性。</summary>
/// <param name="userRepository">从 MySQL 重新读取用户、角色和菜单权限的仓储。</param>
/// <param name="sessionStore">Java login_tokens:{uuid} Redis 会话存储。</param>
/// <param name="logger">审计与并发冲突日志。</param>
public sealed class RuoYiLoginSessionRefresher(
    IRuoYiLoginUserRepository userRepository,
    IRuoYiSessionStore sessionStore,
    ILogger<RuoYiLoginSessionRefresher> logger) : IRuoYiLoginSessionRefresher
{
    /// <inheritdoc/>
    public async Task<bool> RefreshCurrentSessionAsync(
        string sessionUuid,
        string userId,
        string userName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionUuid);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        cancellationToken.ThrowIfCancellationRequested();

        var oldJson = await sessionStore.GetAsync(sessionUuid, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;
        if (oldJson is null || !RuoYiLoginSessionReader.TryRead(
                oldJson, sessionUuid, now, out var existingSession) || existingSession is null)
        {
            return false;
        }

        if (!string.Equals(existingSession.UserId, userId, StringComparison.Ordinal) ||
            !string.Equals(existingSession.UserName, userName, StringComparison.Ordinal))
        {
            logger.LogWarning("拒绝刷新不匹配的 RuoYi 会话身份；Session={SessionUuid}", sessionUuid);
            return false;
        }

        var freshUser = await userRepository.FindByUserNameAsync(userName, cancellationToken)
            .ConfigureAwait(false);
        if (freshUser is null ||
            !string.Equals(freshUser.UserId, userId, StringComparison.Ordinal) ||
            freshUser.Status != "0" ||
            freshUser.DeleteFlag != "0")
        {
            return false;
        }

        if (!RuoYiLoginSessionJsonUpdater.TryUpdate(
                oldJson, freshUser.UserProperties, freshUser.Roles,
                freshUser.Permissions, out var updatedJson))
        {
            logger.LogWarning("无法更新 RuoYi LoginUser JSON 结构；Session={SessionUuid}", sessionUuid);
            return false;
        }

        var remaining = DateTimeOffset.FromUnixTimeMilliseconds(existingSession.ExpireTimeUnixMs) - now;
        if (remaining <= TimeSpan.Zero)
        {
            return false;
        }

        var refreshed = await sessionStore.TryRefreshAsync(
            sessionUuid, oldJson, updatedJson, remaining, cancellationToken).ConfigureAwait(false);
        if (!refreshed)
        {
            logger.LogWarning(
                "RuoYi LoginUser 权限刷新发生并发会话变更；Session={SessionUuid}",
                sessionUuid);
        }

        return refreshed;
    }
}
