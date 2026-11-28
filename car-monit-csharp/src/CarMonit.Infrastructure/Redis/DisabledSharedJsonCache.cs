/*
 * @description 在本地未配置 Redis 时提供显式禁用适配器，避免伪造共享状态已持久化。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时的无状态实现。</summary>
/// <remarks>仅用于本地开发/不需要共享缓存的测试环境；生产如需共享状态必须启用真实 Redis。</remarks>
public sealed class DisabledSharedJsonCache : ISharedJsonCache
{
    /// <summary>创建禁用实现并明确记录共享缓存不可用状态。</summary>
    /// <param name="logger">用于发出一次性配置告警的日志记录器。</param>
    public DisabledSharedJsonCache(ILogger<DisabledSharedJsonCache> logger)
    {
        logger.LogWarning("RedisSharing:Enabled=false；跨进程缓存/共享状态当前不可用。");
    }

    /// <inheritdoc/>
    public ValueTask<T?> GetAsync<T>(
        string domain,
        string id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<T?>(default);
    }

    /// <inheritdoc/>
    public ValueTask SetAsync<T>(
        string domain,
        string id,
        T value,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask RemoveAsync(
        string domain,
        string id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }
}
