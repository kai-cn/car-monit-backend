using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现收费关联记录筛选、分页和维护用例。</summary>
public sealed class CarFeeRecordService(ICarFeeRecordRepository repository) : ICarFeeRecordService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarFeeRecord>> QueryAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarFeeRecord> Rows, long Total)> QueryPageAsync(CarFeeRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarFeeRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarFeeRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId), "收费记录写入必须具有有效登录用户。");
        item.ExceptId = item.ExceptId?.Trim();
        if (string.IsNullOrWhiteSpace(item.ExceptId) && string.IsNullOrWhiteSpace(item.Id))
            throw new ArgumentException("新增收费记录必须提供关联异常流水 ID（exceptId）。", nameof(item));
        if (item.ExceptId?.Length > 50) throw new ArgumentException("关联异常流水 ID 不能超过 50 个字符。", nameof(item.ExceptId));
        if (!string.IsNullOrWhiteSpace(item.Id) && item.Id.Trim().Length > 50)
            throw new ArgumentException("收费记录 ID 不能超过 50 个字符。", nameof(item.Id));
        if (item.CarNo?.Length > 100) throw new ArgumentException("车牌号不能超过 100 个字符。", nameof(item.CarNo));
        if (item.Amount.HasValue && decimal.Round(item.Amount.Value, 2) != item.Amount.Value)
            throw new ArgumentException("收费金额最多保留两位小数。", nameof(item.Amount));
        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条收费关联记录。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("收费记录 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }
}
