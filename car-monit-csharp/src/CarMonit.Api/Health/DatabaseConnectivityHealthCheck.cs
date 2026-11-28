/**
 * @description 为 Kubernetes readiness 提供真实数据库连接检查，liveness 不受数据库故障影响。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies Microsoft.Extensions.Diagnostics.HealthChecks
 */
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CarMonit.Api.Health;

/// <summary>
/// 检查配置的数据库 Provider 是否能建立连接。
/// </summary>
/// <param name="connectionFactory">数据库连接工厂，不可为 null。</param>
public sealed class DatabaseConnectivityHealthCheck(IDbConnectionFactory connectionFactory) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection =
                await connectionFactory.OpenConnectionAsync(cancellationToken);
            return HealthCheckResult.Healthy("Database connection succeeded.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return HealthCheckResult.Unhealthy(
                "Database connection failed, provider is unavailable, or configuration is missing.");
        }
    }
}
