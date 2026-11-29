using System.Globalization;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>从 Java 兼容键 sys_config:warning_trigger_timespan 读取预警通知时间窗口。</summary>
/// <param name="multiplexer">与 Java backend 共享的 Redis 连接。</param>
/// <param name="logger">配置解析失败日志。</param>
public sealed class RuoYiRedisCarWarningInfoTriggerConfig(
    IConnectionMultiplexer multiplexer,
    ILogger<RuoYiRedisCarWarningInfoTriggerConfig> logger) : ICarWarningInfoTriggerConfig
{
    private readonly IDatabase _database = multiplexer.GetDatabase();
    private const int DefaultMinutes = 10;

    /// <inheritdoc/>
    public async Task<int> GetMinutesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var value = await _database.StringGetAsync("sys_config:warning_trigger_timespan")
                .WaitAsync(cancellationToken).ConfigureAwait(false);
            if (value.IsNullOrEmpty) return DefaultMinutes;

            var raw = value.ToString().Trim();
            if (raw.StartsWith('"') && raw.EndsWith('"'))
            {
                raw = JsonSerializer.Deserialize<string>(raw) ?? raw;
            }

            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes)
                   && minutes is > 0 and <= 1440
                ? minutes
                : DefaultMinutes;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "读取预警阈值 sys_config:warning_trigger_timespan 失败，使用默认 10 分钟。");
            return DefaultMinutes;
        }
    }
}
