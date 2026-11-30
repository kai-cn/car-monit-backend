/*
 * @description 定义 Java SysLogininforService/SysOperLogService 的管理端应用服务。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>系统登录和操作审计日志管理用例。</summary>
public interface ISysMonitorLogService
{
    /// <summary>分页查询登录日志，页大小限定 1–200。</summary>
    Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforAsync(
        SysLogininforQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>分页查询操作日志，页大小限定 1–200。</summary>
    Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogAsync(
        SysOperLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>导出使用的登录日志读取，最大 5000 行。</summary>
    Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforForExportAsync(
        SysLogininforQuery query, CancellationToken cancellationToken = default);
    /// <summary>导出使用的操作日志读取，最大 5000 行。</summary>
    Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogForExportAsync(
        SysOperLogQuery query, CancellationToken cancellationToken = default);
    /// <summary>批量删除登录日志；一次最多 500 个 ID。</summary>
    Task<int> DeleteLogininforAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default);
    /// <summary>清空登录日志表。</summary>
    Task CleanLogininforAsync(CancellationToken cancellationToken = default);
    /// <summary>批量删除操作日志；一次最多 500 个 ID。</summary>
    Task<int> DeleteOperLogAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default);
    /// <summary>清空操作日志表。</summary>
    Task CleanOperLogAsync(CancellationToken cancellationToken = default);
}
