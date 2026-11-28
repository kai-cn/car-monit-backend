/*
 * @description Redis 未启用时 fail-closed，避免 Java 登录会话校验降级为匿名访问。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无 Redis 时拒绝所有会话读取和续期的存储实现。</summary>
public sealed class UnavailableRuoYiSessionStore : IRuoYiSessionStore
{
    /// <inheritdoc/>
    public Task<string?> GetAsync(string uuid, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；无法验证 Java 登录会话。");
    }

    /// <inheritdoc/>
    public Task<bool> TryRefreshAsync(
        string uuid, string expectedJson, string updatedJson,
        TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；无法续期 Java 登录会话。");
    }
}
