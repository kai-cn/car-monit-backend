/*
 * @description 实现 car_track_info 管理记录的查询、坐标解析、保存和软删除。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>车辆轨迹管理元数据服务。</summary>
/// <param name="repository">管理 MySQL car_track_info 仓储。</param>
public sealed class CarTrackInfoService(ICarTrackInfoRepository repository) : ICarTrackInfoService
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarTrackInfo>> QueryAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default)
    {
        var rows = await repository.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        EnrichCoordinates(rows);
        return rows;
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarTrackInfo> Rows, long Total)> QueryPageAsync(CarTrackInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        var result = await repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken).ConfigureAwait(false);
        EnrichCoordinates(result.Rows);
        return result;
    }

    /// <inheritdoc/>
    public async Task<CarTrackInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var item = await repository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is not null) EnrichCoordinates([item]);
        return item;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarTrackInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId), "轨迹管理记录写入必须具有有效登录用户。");
        ValidateLength(item.Id, 50, nameof(item.Id));
        ValidateLength(item.CarId, 50, nameof(item.CarId));
        ValidateLength(item.CarNo, 100, nameof(item.CarNo));
        ValidateLength(item.Longitude, 100, nameof(item.Longitude));
        ValidateLength(item.Latitude, 100, nameof(item.Latitude));
        ValidateLength(item.DeviceType, 100, nameof(item.DeviceType));
        ValidateLength(item.DeviceNo, 100, nameof(item.DeviceNo));
        ValidateLength(item.LaneNo, 100, nameof(item.LaneNo));
        ValidateLength(item.RoadSectionId, 100, nameof(item.RoadSectionId));
        ValidateLength(item.RoadSectionName, 100, nameof(item.RoadSectionName));
        ValidateLength(item.BackCol1, 100, nameof(item.BackCol1));
        ValidateLength(item.BackCol2, 100, nameof(item.BackCol2));
        ValidateLength(item.Status, 10, nameof(item.Status));
        ValidateLength(item.Remark, 500, nameof(item.Remark));
        if (item.SnapPic is not null && Encoding.UTF8.GetByteCount(item.SnapPic) > 65_535)
            throw new ArgumentOutOfRangeException(nameof(item.SnapPic), "抓拍图片字段超过 MySQL TEXT 允许的 65535 字节。");
        if (item.TrackJosn is not null && Encoding.UTF8.GetByteCount(item.TrackJosn) > 16_777_215)
            throw new ArgumentOutOfRangeException(nameof(item.TrackJosn), "轨迹 JSON 超过 MySQL MEDIUMTEXT 允许的字节数.");
        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条轨迹管理记录。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("轨迹管理记录 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    private static void EnrichCoordinates(IEnumerable<CarTrackInfo> rows)
    {
        foreach (var row in rows)
        {
            row.LongitudeDec = ParseCoordinate(row.Longitude);
            row.LatitudeDec = ParseCoordinate(row.Latitude);
        }
    }

    private static decimal? ParseCoordinate(string? value) =>
        decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static void ValidateLength(string? value, int maxLength, string parameterName)
    {
        if (value is not null && value.Length > maxLength)
            throw new ArgumentOutOfRangeException(parameterName, $"字段长度不能超过 {maxLength} 个字符。");
    }
}
