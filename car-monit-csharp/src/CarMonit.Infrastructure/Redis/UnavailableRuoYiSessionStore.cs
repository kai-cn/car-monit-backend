/*
 * @description 在 Redis 未启用时拒绝所有 RuoYi 会话读取，防止业务路由退化为匿名访问。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>无 Redis 时 fail-closed 的 Java 会话存储替代品。</summary>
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
