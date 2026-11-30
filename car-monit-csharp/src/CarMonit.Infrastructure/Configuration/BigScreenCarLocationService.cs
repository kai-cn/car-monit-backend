/*
 * @description 从 Redis car_list 快照计算大屏重点车辆地图点位，复刻 Java 多值 contains 过滤。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>读取共享重点车辆快照并返回地图点位。</summary>
/// <param name="snapshotReader">Java car_list 快照读取器。</param>
public sealed class BigScreenCarLocationService(ICarInfoSnapshotReader snapshotReader)
{
    /// <summary>按 Java CarInfoService.carLocation 规则过滤重点车辆并返回坐标。</summary>
    /// <param name="query">地图筛选参数。</param>
    /// <param name="cancellationToken">Redis 快照读取取消信号。</param>
    /// <returns>状态为 1、坐标有效且筛选条件匹配的点位。</returns>
    /// <exception cref="InvalidOperationException">共享 Redis car_list 缺失或无效时抛出。</exception>
    public async Task<IReadOnlyList<BigScreenCarLocation>> QueryAsync(
        CarLocationParam query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = await snapshotReader.GetCarListAsync(cancellationToken).ConfigureAwait(false);
        if (rows is null)
        {
            throw new InvalidOperationException("Redis car_list 快照不存在；请先执行重点车辆快照刷新。");
        }

        var result = new List<BigScreenCarLocation>();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(row.Status, "1", StringComparison.Ordinal))
            {
                continue;
            }

            var deviceCodes = row.GantryCode ?? "";
            if (!ContainsAny(deviceCodes, query.RoadCode) ||
                !ContainsAny(deviceCodes, query.SectionCode) ||
                !ContainsAny(deviceCodes, query.TollCode) ||
                !ContainsAny(deviceCodes, query.GantryCode) ||
                !ContainsAny(deviceCodes, query.Fwqbm) ||
                !ContainsAny(row.EscapedType, query.EscapedType) ||
                !ContainsAny(row.CarNo, query.CarNoQuery))
            {
                continue;
            }

            var lonText = row.LastPassLongitude?.Trim();
            var latText = row.LastPassLatitude?.Trim();
            if (!decimal.TryParse(lonText, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ||
                !decimal.TryParse(latText, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat))
            {
                continue;
            }

            result.Add(new BigScreenCarLocation
            {
                Id = row.Id,
                CarNo = row.CarNo,
                CarType = row.CarType,
                Lon = lon,
                Lat = lat,
                LonStr = lonText,
                LatStr = latText,
                Status = row.Status,
                LastPassType = row.LastPassType
            });
        }

        return result;
    }

    /// <summary>按 Java CommonUtil.isExitsStr：筛选值可含多个逗号分隔片段，只要任一片段包含即匹配。</summary>
    private static bool ContainsAny(string? source, string? values)
    {
        if (string.IsNullOrWhiteSpace(values))
        {
            return true;
        }

        if (string.IsNullOrEmpty(source))
        {
            return false;
        }

        return values.Trim().TrimEnd(',')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(value => value.Length > 0 && source.Contains(value, StringComparison.Ordinal));
    }
}
