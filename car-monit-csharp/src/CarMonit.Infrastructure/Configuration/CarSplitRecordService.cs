/*
 * @description 实现拆分流水管理记录的分页、精确筛选、保存和软删除用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>拆分流水管理记录应用服务。</summary>
/// <param name="repository">MySQL 拆分流水仓储。</param>
public sealed class CarSplitRecordService(ICarSplitRecordRepository repository) : ICarSplitRecordService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarSplitRecord>> QueryAsync(
        CarSplitRecordQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarSplitRecord> Rows, long Total)> QueryPageAsync(
        CarSplitRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarSplitRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarSplitRecord item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "拆分流水记录写入必须具有有效登录用户。");
        }

        ValidateLength(item.Id, 50, nameof(item.Id));
        ValidateLength(item.CarId, 50, nameof(item.CarId));
        ValidateLength(item.CarNo, 100, nameof(item.CarNo));
        ValidateLength(item.CarType, 50, nameof(item.CarType));
        ValidateLength(item.CarVehicle, 50, nameof(item.CarVehicle));
        ValidateLength(item.PassType, 100, nameof(item.PassType));
        ValidateLength(item.InStationId, 100, nameof(item.InStationId));
        ValidateLength(item.InStation, 100, nameof(item.InStation));
        ValidateLength(item.OutStationId, 100, nameof(item.OutStationId));
        ValidateLength(item.OutStation, 100, nameof(item.OutStation));
        ValidateLength(item.BackCol1, 100, nameof(item.BackCol1));
        ValidateLength(item.BackCol2, 100, nameof(item.BackCol2));
        ValidateLength(item.Status, 10, nameof(item.Status));

        if (item.Amount.HasValue &&
            (decimal.Round(item.Amount.Value, 2) != item.Amount.Value ||
             decimal.Abs(item.Amount.Value) >= 10_000_000_000_000_000_000m))
        {
            throw new ArgumentOutOfRangeException(nameof(item.Amount), "拆分金额必须符合 decimal(19,2) 精度和范围。");
        }

        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0)
        {
            return 0;
        }

        if (normalized.Length > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条拆分流水记录。");
        }

        if (normalized.Any(value => value.Length > 50))
        {
            throw new ArgumentException("拆分流水 ID 不能超过 50 个字符。", nameof(ids));
        }

        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateLength(string? value, int maxLength, string parameterName)
    {
        if (value is not null && value.Length > maxLength)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"字段长度不能超过 {maxLength} 个字符。");
        }
    }
}
