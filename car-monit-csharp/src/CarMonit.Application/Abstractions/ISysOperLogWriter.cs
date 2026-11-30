/*
 * @description 定义将管理操作审计记录写入后台业务 MySQL 的最小持久化端口。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Data.Common;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>将一条 RuoYi 风格 SysOperLog 插入系统操作日志表。</summary>
public interface ISysOperLogWriter
{
    /// <summary>写入操作审计记录。</summary>
    /// <param name="entry">已经完成敏感字段过滤的记录实体。</param>
    /// <param name="cancellationToken">数据库命令取消信号。</param>
    /// <returns>表示记录提交完成的任务。</returns>
    /// <exception cref="DbException">数据库连接、SQL 或约束异常时抛出。</exception>
    Task InsertAsync(SysOperLog entry, CancellationToken cancellationToken = default);
}
