/*
 * @description 实现监控日志查询边界、页大小限制和批量删除门禁。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统监控日志管理应用服务。</summary>
/// <param name="repository">MySQL 登录/操作日志仓储。</param>
public sealed class SysMonitorLogService(ISysMonitorLogRepository repository) : ISysMonitorLogService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforAsync(
        SysLogininforQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return repository.QueryLogininforAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogAsync(
        SysOperLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return repository.QueryOperLogAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysLogininfor> Rows, long Total)> QueryLogininforForExportAsync(
        SysLogininforQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryLogininforAsync(query, 1, 5000, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysOperLog> Rows, long Total)> QueryOperLogForExportAsync(
        SysOperLogQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryOperLogAsync(query, 1, 5000, cancellationToken);

    /// <inheritdoc/>
    public Task<int> DeleteLogininforAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default) =>
        repository.DeleteLogininforAsync(NormalizeIds(ids), cancellationToken);

    /// <inheritdoc/>
    public Task CleanLogininforAsync(CancellationToken cancellationToken = default) =>
        repository.CleanLogininforAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<int> DeleteOperLogAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken = default) =>
        repository.DeleteOperLogAsync(NormalizeIds(ids), cancellationToken);

    /// <inheritdoc/>
    public Task CleanOperLogAsync(CancellationToken cancellationToken = default) =>
        repository.CleanOperLogAsync(cancellationToken);

    private static IReadOnlyList<long> NormalizeIds(IReadOnlyList<long> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var values = ids.Where(id => id > 0).Distinct().ToArray();
        if (values.Length != ids.Count)
            throw new ArgumentException("日志 ID 必须是互不重复的正整数。", nameof(ids));
        if (values.Length > 500)
            throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条日志记录。");
        return values;
    }
}
