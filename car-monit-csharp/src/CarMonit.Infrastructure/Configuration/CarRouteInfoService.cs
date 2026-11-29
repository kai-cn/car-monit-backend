/*
 * @description 实现常用路线主档查询、分页、保存和批量删除应用用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>常用路线主档服务。</summary>
/// <param name="repository">MySQL 常用路线仓储。</param>
public sealed class CarRouteInfoService(ICarRouteInfoRepository repository) : ICarRouteInfoService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarRouteInfo>> QueryAsync(
        CarRouteInfoQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarRouteInfo> Rows, long Total)> QueryPageAsync(
        CarRouteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarRouteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarRouteInfo item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "常用路线写入必须具有有效登录用户。");
        }

        ValidateLength(item.Id, 50, nameof(item.Id));
        ValidateLength(item.CarId, 50, nameof(item.CarId));
        ValidateLength(item.CarNo, 100, nameof(item.CarNo));
        ValidateLength(item.CarType, 32, nameof(item.CarType));
        ValidateLength(item.CarVehicle, 32, nameof(item.CarVehicle));
        ValidateLength(item.StartAddress, 500, nameof(item.StartAddress));
        ValidateLength(item.EndAddress, 500, nameof(item.EndAddress));
        ValidateLength(item.StartLongitude, 64, nameof(item.StartLongitude));
        ValidateLength(item.StartLatitude, 64, nameof(item.StartLatitude));
        ValidateLength(item.EndLongitude, 64, nameof(item.EndLongitude));
        ValidateLength(item.EndLatitude, 64, nameof(item.EndLatitude));
        ValidateLength(item.BackCol1, 500, nameof(item.BackCol1));
        ValidateLength(item.BackCol2, 500, nameof(item.BackCol2));
        ValidateLength(item.Status, 1, nameof(item.Status));

        if (item.RouteDetail is { Length: > 1_048_576 })
        {
            throw new ArgumentOutOfRangeException(nameof(item.RouteDetail), "路线 JSON 快照不能超过 1 MiB。");
        }

        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (normalized.Length == 0)
        {
            return 0;
        }

        if (normalized.Length > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条常用路线。");
        }

        if (normalized.Any(value => value.Length > 50))
        {
            throw new ArgumentException("常用路线 ID 不能超过 50 个字符。", nameof(ids));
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
