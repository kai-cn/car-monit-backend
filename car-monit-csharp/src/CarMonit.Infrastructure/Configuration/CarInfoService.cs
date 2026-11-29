using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现 Java ICarInfoService 的车辆档案基础 CRUD 行为。</summary>
/// <param name="repository">后台 MySQL 车辆档案仓储。</param>
public sealed class CarInfoService(ICarInfoRepository repository) : ICarInfoService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarInfo>> QueryAsync(CarInfo query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarInfo> Rows, long Total)> QueryPageAsync(
        CarInfo query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<CarInfoSaveResult> SaveAsync(
        CarInfo item, long userId, long? epsId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "车辆档案写入必须有有效登录用户。");
        }

        item.CarNo = NormalizePlate(item.CarNo);
        if (item.CarNo.Length is < 2 or > 100)
        {
            throw new ArgumentException("车牌号不能为空且长度必须在 2 到 100 个字符之间。", nameof(item.CarNo));
        }

        if (!string.IsNullOrWhiteSpace(item.Id))
        {
            item.Id = item.Id.Trim();
            if (item.Id.Length > 50)
            {
                throw new ArgumentException("车辆主键不能超过 50 个字符。", nameof(item.Id));
            }
        }

        return await repository.SaveAsync(item, userId, epsId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (normalized.Length == 0)
        {
            return 0;
        }

        if (normalized.Length > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 辆车。");
        }

        if (normalized.Any(id => id.Length > 50))
        {
            throw new ArgumentException("车辆主键长度不能超过 50 个字符。", nameof(ids));
        }

        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizePlate(string? value) =>
        new((value ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).ToArray());
}
