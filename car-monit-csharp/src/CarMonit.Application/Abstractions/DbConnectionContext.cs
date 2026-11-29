/*
 * @description 以安全的数据库连接/事务上下文承载同一用例跨 Repository 的原子核实事务。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data.Common;

namespace CarMonit.Application.Abstractions;

/// <summary>由 Application service 显式创建并共享给同一业务事务内 Repository 的连接上下文。</summary>
/// <remarks>上下文所有者负责 Dispose；Repository 不得在使用共享上下文时自行提交或释放事务。</remarks>
public sealed class DbConnectionContext : IAsyncDisposable
{
    /// <summary>创建可复用连接与事务上下文。</summary>
    /// <param name="connection">已打开的管理数据库连接。</param>
    /// <param name="transaction">已启动的数据库事务。</param>
    public DbConnectionContext(DbConnection connection, DbTransaction transaction)
    {
        Connection = connection ?? throw new ArgumentNullException(nameof(connection));
        Transaction = transaction ?? throw new ArgumentNullException(nameof(transaction));
    }

    /// <summary>当前业务事务使用的数据库连接。</summary>
    public DbConnection Connection { get; }
    /// <summary>当前业务事务使用的数据库事务。</summary>
    public DbTransaction Transaction { get; }

    /// <summary>释放事务和连接。提交/回滚须由创建者显式执行。</summary>
    public async ValueTask DisposeAsync()
    {
        await Transaction.DisposeAsync().ConfigureAwait(false);
        await Connection.DisposeAsync().ConfigureAwait(false);
    }
}
