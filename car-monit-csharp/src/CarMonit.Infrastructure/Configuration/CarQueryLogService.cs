using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现查询日志 CRUD，以及 Java ICarQueryLogService.queryLog 的显式调用版本。</summary>
public sealed class CarQueryLogService(ICarQueryLogRepository repository) : ICarQueryLogService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarQueryLog>> QueryAsync(CarQueryLogQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarQueryLog> Rows, long Total)> QueryPageAsync(CarQueryLogQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarQueryLog?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarQueryLog item, long actorUserId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (actorUserId <= 0) throw new ArgumentOutOfRangeException(nameof(actorUserId));
        return await repository.SaveAsync(item, actorUserId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task RecordAsync(string queryCondition, string modelType, string menuPoint, long userId,
        string? userName, string? userIp, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        var item = new CarQueryLog
        {
            UserId = userId.ToString(CultureInfo.InvariantCulture),
            UserName = userName,
            UserIp = userIp,
            ModelType = modelType,
            MenuPoint = menuPoint,
            QueryCondition = queryCondition
        };
        return SaveAsync(item, userId, epsId, tenantId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条查询日志。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("查询日志 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }
}
