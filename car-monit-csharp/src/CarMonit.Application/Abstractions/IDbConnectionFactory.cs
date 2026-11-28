using System.Data.Common;

namespace CarMonit.Application.Abstractions;

/// <summary>ADO.NET port. The engine/provider stays configurable until DB baseline is confirmed.</summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
