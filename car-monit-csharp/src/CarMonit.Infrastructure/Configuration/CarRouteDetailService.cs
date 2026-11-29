using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现常用路线明细筛选、分页、维护用例。</summary>
public sealed class CarRouteDetailService(ICarRouteDetailRepository repository) : ICarRouteDetailService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarRouteDetail>> QueryAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarRouteDetail> Rows, long Total)> QueryPageAsync(CarRouteDetailQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarRouteDetail?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarRouteDetail item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId), "路线明细写入必须具有有效登录用户。");
        if (!string.IsNullOrWhiteSpace(item.Id) && item.Id.Trim().Length > 50)
            throw new ArgumentException("路线明细 ID 不能超过 50 个字符。", nameof(item.Id));
        if (item.CarNo?.Length > 100) throw new ArgumentException("车牌号不能超过 100 个字符。", nameof(item.CarNo));
        if (item.LastPassPicture?.Length > 500) throw new ArgumentException("最后通行图片地址不能超过 500 个字符。", nameof(item.LastPassPicture));
        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条路线明细。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("路线明细 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }
}
