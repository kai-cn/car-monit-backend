/*
 * @description 在启用 Redis 时检查会话/缓存连接，防止认证依赖故障被误报为 ready。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>验证 Redis multiplexer 能成功执行 PING。</summary>
/// <param name="multiplexer">依赖注入容器管理的 Redis multiplexer。</param>
public sealed class RedisConnectivityHealthCheck(IConnectionMultiplexer multiplexer) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var database = multiplexer.GetDatabase();
            await database.PingAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy("Redis session/cache connection succeeded.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return HealthCheckResult.Unhealthy("Redis session/cache connection failed.");
        }
    }
}
