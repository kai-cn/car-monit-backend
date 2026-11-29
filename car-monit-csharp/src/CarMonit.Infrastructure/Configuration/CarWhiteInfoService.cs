using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现白名单 CRUD 和 Java white_car_list 缓存投影读写。</summary>
/// <param name="repository">MySQL 白名单档案仓储。</param>
/// <param name="cache">固定 white_car_list Redis 快照适配器。</param>
/// <param name="logger">记录数据库提交后 Redis 写入异常的结构化日志。</param>
public sealed class CarWhiteInfoService(
    ICarWhiteInfoRepository repository,
    ICarWhiteInfoCache cache,
    ILogger<CarWhiteInfoService> logger) : ICarWhiteInfoService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarWhiteInfo>> QueryAsync(CarWhiteInfoQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);
    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarWhiteInfo> Rows, long Total)> QueryPageAsync(
        CarWhiteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);
    /// <inheritdoc/>
    public Task<CarWhiteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarWhiteInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        Validate(item, userId);
        var id = await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
        await RefreshSnapshotAfterCommitAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 条白名单。");
        var count = await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
        if (count > 0) await RefreshSnapshotAfterCommitAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWhiteInfo>> GetCachedListAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var cached = await cache.GetAsync(cancellationToken).ConfigureAwait(false);
            if (cached is not null) return cached;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) { logger.LogWarning(exception, "读取 white_car_list Redis 快照失败，回源 MySQL。"); }

        var rows = await repository.QueryAsync(new CarWhiteInfoQuery(), cancellationToken).ConfigureAwait(false);
        await TryWriteSnapshotAsync(rows, cancellationToken).ConfigureAwait(false);
        return rows;
    }

    private async Task RefreshSnapshotAfterCommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            // The Java consumer uses the entire active whitelist as one cache value.
            var rows = await repository.QueryAsync(new CarWhiteInfoQuery(), cancellationToken).ConfigureAwait(false);
            await cache.SetAsync(rows, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            // Database commit already succeeded; never imply that a cache failure rolled back the change.
            logger.LogError(exception, "白名单 MySQL 已提交，但 white_car_list Redis 快照刷新失败。");
        }
    }

    private async Task TryWriteSnapshotAsync(IReadOnlyList<CarWhiteInfo> rows, CancellationToken cancellationToken)
    {
        try { await cache.SetAsync(rows, cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) { logger.LogWarning(exception, "回填 white_car_list Redis 快照失败，继续返回 MySQL 结果。"); }
    }

    private static void Validate(CarWhiteInfo item, long userId)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        if (item.Id?.Length > 50) throw new ArgumentException("白名单 ID 不能超过 50 个字符。", nameof(item.Id));
        if (item.CarNo?.Length > 100) throw new ArgumentException("车牌号不能超过 100 个字符。", nameof(item.CarNo));
        if (item.PlateColor?.Length > 10) throw new ArgumentException("车牌颜色编码不能超过 10 个字符。", nameof(item.PlateColor));
        if (item.CarType?.Length > 50 || item.CarVehicle?.Length > 50) throw new ArgumentException("车型和车种编码不能超过 50 个字符。");
        if (item.FileIds?.Length > 500) throw new ArgumentException("附件 ID 不能超过 500 个字符。", nameof(item.FileIds));
        if (item.Remark?.Length > 500) throw new ArgumentException("备注不能超过 500 个字符。", nameof(item.Remark));
    }
}
