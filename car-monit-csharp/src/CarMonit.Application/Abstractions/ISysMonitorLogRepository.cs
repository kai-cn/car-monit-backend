/*
 * @description 定义系统登录日志与操作日志的持久化查询和运维清理边界。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>系统监控日志数据访问端口。</summary>
public interface ISysMonitorLogRepository
{
    /// <summary>分页查询登录日志。</summary>
    Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforAsync(
        SysLogininforQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>分页查询操作日志。</summary>
    Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogAsync(
        SysOperLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键批量删除登录日志。</summary>
    Task<int> DeleteLogininforAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default);
    /// <summary>清空登录日志表；对应 Java TRUNCATE。</summary>
    Task CleanLogininforAsync(CancellationToken cancellationToken = default);
    /// <summary>按主键批量删除操作日志。</summary>
    Task<int> DeleteOperLogAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default);
    /// <summary>清空操作日志表；对应 Java TRUNCATE。</summary>
    Task CleanOperLogAsync(CancellationToken cancellationToken = default);
}
