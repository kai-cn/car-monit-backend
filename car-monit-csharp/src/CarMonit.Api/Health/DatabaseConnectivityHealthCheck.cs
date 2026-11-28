using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CarMonit.Api.Health;

/// <summary>Readiness performs a real connection attempt; liveness does not depend on the DB.</summary>
public sealed class DatabaseConnectivityHealthCheck(IDbConnectionFactory connectionFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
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
