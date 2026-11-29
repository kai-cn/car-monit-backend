using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Redis;

/// <summary>Redis 未启用时使用 Java 默认 10 分钟预警触发窗口。</summary>
/// <param name="logger">配置缓存不可用日志。</param>
public sealed class DisabledCarWarningInfoTriggerConfig(ILogger<DisabledCarWarningInfoTriggerConfig> logger) : ICarWarningInfoTriggerConfig
{
    /// <inheritdoc/>
    public Task<int> GetMinutesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("Redis 未启用，warning_trigger_timespan 配置使用 10 分钟默认值。");
        return Task.FromResult(10);
    }
}
