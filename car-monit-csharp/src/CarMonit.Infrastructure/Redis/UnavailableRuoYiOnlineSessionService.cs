/*
 * @description Redis 未启用时拒绝在线用户枚举和强制注销操作。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无 Redis 环境的在线会话 fail-closed 实现。</summary>
public sealed class UnavailableRuoYiOnlineSessionService : IRuoYiOnlineSessionService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysUserOnline>> QueryAsync(
        string? ipaddr, string? userName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；无法列出在线用户会话。");
    }

    /// <inheritdoc/>
    public Task<bool> ForceLogoutAsync(string tokenId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；无法强制注销在线用户会话。");
    }
}
