using System.Globalization;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现预警车辆查询、详情轨迹拼装、在线 Top-100 快照和用户告警判定。</summary>
/// <param name="repository">MySQL 预警记录仓储。</param>
/// <param name="cache">兼容 Java Redis 预警列表、订阅范围和车辆轨迹缓存。</param>
/// <param name="configService">读取 warning_trigger_timespan 系统参数。</param>
/// <param name="configuration">读取 isLocalhost 兼容配置，决定详情轨迹展示服务区或收费站节点。</param>
/// <param name="logger">记录 Redis 不可用及缓存回填异常。</param>
public sealed class CarWarningInfoService(
    ICarWarningInfoRepository repository,
    ICarWarningInfoCache cache,
    ISysConfigService configService,
    IConfiguration configuration,
    ILogger<CarWarningInfoService> logger) : ICarWarningInfoService
{
    private const int DefaultTriggerMinutes = 10;
    private const string VoiceNoticeType = "1";
    private const string StationCapture = "StationCapture";
    private const string GantryCapture = "GantryCapture";
    private const string ServiceAreaCapture = "ServiceAreaCapture";

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarWarningInfo> Rows, long Total)> QueryPageAsync(
        CarWarningInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public async Task<CarWarningInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var item = await repository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null || string.IsNullOrWhiteSpace(item.CarNo) || string.IsNullOrWhiteSpace(item.GantryStationId))
        {
            return item;
        }

        try
        {
            var history = await cache.GetTrailHistoryAsync(item.CarNo, cancellationToken).ConfigureAwait(false);
            item.TrailFwqList = ExtractRelatedFacilities(
                history, item.GantryStationId,
                string.Equals(configuration["isLocalhost"], "local", StringComparison.Ordinal)
                    ? StationCapture
                    : ServiceAreaCapture);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "读取车牌 {CarNo} 的历史轨迹缓存失败，预警详情不包含关联设施点。", item.CarNo);
            item.TrailFwqList = [];
        }

        return item;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarWarningInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default)
    {
        Validate(item, userId);
        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = NormalizeIds(ids);
        return normalized.Length == 0
            ? 0
            : await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteByTrackIdsAsync(
        IReadOnlyList<string> trackIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trackIds);
        var normalized = NormalizeIds(trackIds);
        return normalized.Length == 0
            ? 0
            : await repository.HardDeleteByTrackIdsAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task UpdateRedisWarningListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await repository.QueryActiveTopAsync(ChinaDateKey(), 100, cancellationToken).ConfigureAwait(false);
        await TrySetSnapshotAsync(rows, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> GetRedisWarningListAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var cached = await cache.GetAsync(cancellationToken).ConfigureAwait(false);
            if (cached is not null) return cached;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "读取 car_warning_list Redis 快照失败，回源 MySQL。");
        }

        var rows = await repository.QueryActiveTopAsync(ChinaDateKey(), 100, cancellationToken).ConfigureAwait(false);
        await TrySetSnapshotAsync(rows, cancellationToken).ConfigureAwait(false);
        return rows;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> SelectLiveListAsync(
        CarWarningLiveQuery query, long userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        var rows = await GetRedisWarningListAsync(cancellationToken).ConfigureAwait(false);
        var facilityCodes = NormalizeCodeList(query.Code);
        if (facilityCodes.Length == 0)
        {
            var captureType = query.Type switch
            {
                "1" => StationCapture,
                "2" => GantryCapture,
                "3" => ServiceAreaCapture,
                _ => null
            };
            if (captureType is not null) facilityCodes = [captureType];
        }

        var filtered = rows.Where(item =>
            Matches(item.TrackNames, query.RoadCode) &&
            Matches(item.TrackNames, query.SectionCode) &&
            Matches(item.TrackNames, query.TollCode) &&
            Matches(item.TrackNames, query.GantryCode) &&
            Matches(item.TrackNames, query.Fwqbm) &&
            facilityCodes.All(code => Matches(item.TrackNames, code)) &&
            Matches(item.EscapedType, query.EscapedType) &&
            Matches(item.CarNo, query.CarNoQuery))
            .ToList();

        foreach (var item in filtered) item.NeedToWarnStr = "0";
        if (filtered.Count == 0) return filtered;

        IReadOnlyList<string> noticeRanges;
        try
        {
            noticeRanges = await cache.GetNoticeRangeIdsAsync(userId, VoiceNoticeType, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "读取用户 {UserId} 的预警范围缓存失败，本次不触发声音提醒。", userId);
            return filtered;
        }

        if (noticeRanges.Count == 0) return filtered;
        var threshold = await GetTriggerMinutesAsync(query.TriggerMinutes, cancellationToken).ConfigureAwait(false);
        var now = ChinaLocalNow();
        foreach (var item in filtered)
        {
            if (item.GantryTime is not { } eventTime) continue;
            if (Math.Abs((now - eventTime).TotalMinutes) > threshold) continue;
            if (noticeRanges.Contains(item.GantryStationId ?? "", StringComparer.Ordinal))
            {
                item.NeedToWarnStr = "1";
            }
        }

        return filtered;
    }

    private async Task<int> GetTriggerMinutesAsync(int fallback, CancellationToken cancellationToken)
    {
        var defaultValue = fallback is > 0 and <= 1440 ? fallback : DefaultTriggerMinutes;
        try
        {
            var value = await configService.GetValueByKeyAsync("warning_trigger_timespan", cancellationToken)
                .ConfigureAwait(false);
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                   parsed is > 0 and <= 1440
                ? parsed
                : defaultValue;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "读取 warning_trigger_timespan 参数失败，使用默认 {Minutes} 分钟。", defaultValue);
            return defaultValue;
        }
    }

    private async Task TrySetSnapshotAsync(
        IReadOnlyList<CarWarningInfo> rows, CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetAsync(rows, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "car_warning_list Redis 快照写入失败；本次请求仍返回 MySQL 结果。");
        }
    }

    private static IReadOnlyList<CarWarningTrailPoint> ExtractRelatedFacilities(
        JsonElement? history, string gantryStationId, string facilityType)
    {
        if (history is not { ValueKind: JsonValueKind.Array } root) return [];
        var matchedTrails = new List<JsonElement>();
        foreach (var group in root.EnumerateArray())
        {
            if (!TryGet(group, "trailList", out var trailList) || trailList.ValueKind != JsonValueKind.Array)
                continue;
            if (trailList.EnumerateArray().Any(point =>
                    string.Equals(GetString(point, "devCode"), gantryStationId, StringComparison.Ordinal)))
            {
                matchedTrails.Add(trailList);
            }
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<CarWarningTrailPoint>();
        foreach (var trail in matchedTrails)
        {
            foreach (var point in trail.EnumerateArray())
            {
                if (!string.Equals(GetString(point, "stateType"), facilityType, StringComparison.Ordinal))
                    continue;
                var name = GetString(point, "devName");
                if (string.IsNullOrWhiteSpace(name) || !names.Add(name)) continue;
                result.Add(new CarWarningTrailPoint
                {
                    DevCode = GetString(point, "devCode"),
                    DevName = name,
                    StateType = GetString(point, "stateType"),
                    Lon = GetDecimal(point, "lon"),
                    Lat = GetDecimal(point, "lat")
                });
            }
        }

        return result;
    }

    private static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static string? GetString(JsonElement element, string name) =>
        TryGet(element, name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString()
            : null;

    private static decimal? GetDecimal(JsonElement element, string name) =>
        TryGet(element, name, out var value) && decimal.TryParse(
            value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;

    private static bool Matches(string? value, string? filter) =>
        string.IsNullOrWhiteSpace(filter) ||
        (!string.IsNullOrEmpty(value) && value.Contains(filter.Trim(), StringComparison.Ordinal));

    private static string[] NormalizeCodeList(string? value) =>
        (value ?? "").Trim().TrimEnd(',')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();

    private static string[] NormalizeIds(IReadOnlyList<string> ids)
    {
        var result = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (result.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多处理 500 个值。");
        if (result.Any(id => id.Length > 100)) throw new ArgumentException("ID 长度不能超过 100 个字符。", nameof(ids));
        return result;
    }

    private static void Validate(CarWarningInfo item, long userId)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        if (item.Id?.Length > 50 || item.CarId?.Length > 50) throw new ArgumentException("车辆/预警主键不能超过 50 个字符。");
        if (item.CarNo?.Length > 100) throw new ArgumentException("车牌号不能超过 100 个字符。", nameof(item.CarNo));
        if (item.TrackId?.Length > 100) throw new ArgumentException("轨迹 ID 不能超过 100 个字符。", nameof(item.TrackId));
    }

    private static string ChinaDateKey() => ChinaLocalNow().ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    private static DateTime ChinaLocalNow()
    {
        TimeZoneInfo zone;
        try { zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"); }
        catch (TimeZoneNotFoundException) { zone = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time"); }
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime;
    }
}
