/**
 * @description 使用 ADO.NET Provider 工厂打开数据库连接，隔离 MySQL/openGauss 的待确认差异。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies System.Data.Common
 */
using System.Data.Common;
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>基于 DbProviderFactories 的连接工厂。</summary>
/// <remarks>Provider invariant name 和连接字符串仅通过部署配置注入，不在代码中写入数据库地址或凭据。</remarks>
public sealed class DbConnectionFactory : IDbConnectionFactory
{
    private readonly string? _providerInvariantName;
    private readonly string? _connectionString;

    /// <summary>创建 Provider-neutral 连接工厂。</summary>
    /// <param name="providerInvariantName">已在进程中注册的 Provider 名称；未配置时连接操作会失败。</param>
    /// <param name="connectionString">目标数据库连接字符串；未配置时连接操作会失败。</param>
    public DbConnectionFactory(string? providerInvariantName, string? connectionString)
    {
        _providerInvariantName = providerInvariantName;
        _connectionString = connectionString;
    }

    /// <inheritdoc/>
    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_providerInvariantName))
        {
            throw new InvalidOperationException("Database:ProviderInvariantName is not configured.");
        }

        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:Primary is not configured.");
        }

        var factory = DbProviderFactories.GetFactory(_providerInvariantName);
        var connection = factory.CreateConnection()
            ?? throw new InvalidOperationException(
                $"ADO.NET provider '{_providerInvariantName}' did not create a connection.");

        connection.ConnectionString = _connectionString;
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
