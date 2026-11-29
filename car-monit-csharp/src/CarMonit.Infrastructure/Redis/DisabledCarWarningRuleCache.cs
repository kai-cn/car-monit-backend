using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时显式告警并返回无规则结果。</summary>
/// <param name="logger">缓存不可用告警日志。</param>
public sealed class DisabledCarWarningRuleCache(ILogger<DisabledCarWarningRuleCache> logger) : ICarWarningRuleCache
{
    /// <inheritdoc/>
    public Task ReplaceAsync(IReadOnlyDictionary<string, IReadOnlyList<string>> rules, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，未刷新 Java car_warning_rule:* 预警规则投影。");
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> GetRangesAsync(long userId, string noticeType, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，无法读取用户预警范围规则；UserId={UserId}", userId);
        return Task.FromResult<IReadOnlyList<string>>([]);
    }
}
