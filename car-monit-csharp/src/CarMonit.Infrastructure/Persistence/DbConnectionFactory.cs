using System.Data.Common;
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>Provider-neutral factory. Requires a provider registered with DbProviderFactories.</summary>
public sealed class DbConnectionFactory(string? providerInvariantName, string? connectionString)
    : IDbConnectionFactory
{
    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerInvariantName))
            throw new InvalidOperationException("Database:ProviderInvariantName is not configured.");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:Primary is not configured.");

        var factory = DbProviderFactories.GetFactory(providerInvariantName);
        var connection = factory.CreateConnection()
            ?? throw new InvalidOperationException($"ADO.NET provider '{providerInvariantName}' did not create a connection.");
        connection.ConnectionString = connectionString;
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
