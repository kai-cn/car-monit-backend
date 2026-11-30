/*
 * @description Redis 未配置时明确拒绝缓存监控读取，避免展示伪造的零值。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Monitoring;

/// <summary>Redis 未启用时返回显式不可用错误。</summary>
public sealed class DisabledRedisCacheMonitorService : IRedisCacheMonitorService
{
    /// <inheritdoc/>
    public Task<RedisCacheMonitorSnapshot> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("RedisSharing:Enabled=false，当前环境未配置 Redis，无法读取缓存监控信息。");
    }
}
