using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时记录缓存不可用并保留数据库写入结果。</summary>
/// <param name="logger">告警日志记录器。</param>
public sealed class DisabledCarWarningRuleCache(ILogger<DisabledCarWarningRuleCache> logger) : ICarWarningRuleCache
{
    /// <inheritdoc/>
    public Task ReplaceAsync(
        IReadOnlyDictionary<string, IReadOnlyList<string>> rules,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，未刷新 Java car_warning_rule:* 预警规则投影。");
        return Task.CompletedTask;
    }
}
