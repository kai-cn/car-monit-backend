/**
 * @description 为业务仓储提供与具体数据库 Provider 解耦的连接创建端口。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies System.Data.Common
 */
using System.Data.Common;

namespace CarMonit.Application.Abstractions;

/// <summary>异步打开数据库连接的基础设施端口。</summary>
public interface IDbConnectionFactory
{
    /// <summary>创建并打开一个数据库连接。</summary>
    /// <param name="cancellationToken">取消信号；默认不主动取消。</param>
    /// <returns>已经打开、由调用方负责释放的连接。</returns>
    /// <exception cref="InvalidOperationException">Provider 或连接字符串未配置时通过 Task 抛出。</exception>
    /// <exception cref="DbException">Provider 报告网络、认证或数据库连接错误时通过 Task 抛出。</exception>
    /// <remarks>
    /// 异常机制：连接操作异常通过返回的 Task 传播；取消通过 OperationCanceledException 传播。
    /// 副作用：建立一个数据库连接，不执行 SQL，也不修改任何数据。
    /// </remarks>
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}
