/*
 * @description Redis 未启用时拒绝导出请求，避免实例本地限流绕过多节点策略。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 缺失时 fail-closed 的限流器。</summary>
public sealed class UnavailableExportRateLimiter : IExportRateLimiter
{
    /// <inheritdoc/>
    public Task<bool> TryAcquireAsync(
        string key, int limit, TimeSpan window, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Redis 未启用；导出分布式限流不可用。");
    }
}
