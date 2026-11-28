/**
 * @description 在后台侧阻止无时间边界、超长时间窗和危险深分页请求进入数据层。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Globalization;
using System.Text.RegularExpressions;

namespace CarMonit.Application.Traffic;

/// <summary>校验车辆流水查询窗口、模糊车牌和分页边界。</summary>
public static class TrafficQueryWindowValidator
{
    private static readonly string[] LocalFormats =
    [
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd'T'HH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd"
    ];

    /// <summary>验证查询是否符合 API 的时间、车牌和分页门禁。</summary>
    /// <param name="query">待验证查询，不可为 null。</param>
    /// <param name="maxPageSize">API 允许的最大页大小，必须大于 0。</param>
    /// <param name="maxWindow">允许的最大 from+size 窗口，必须大于 0。</param>
    /// <param name="maxDays">最大时间范围天数，项目约定为 365。</param>
    /// <param name="supportsCursor">调用方是否会把 PIT/search_after 游标交给 V3 API。</param>
    /// <exception cref="ArgumentNullException">query 为 null 时同步抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">分页配置或请求页码超出允许范围时抛出。</exception>
    /// <exception cref="ArgumentException">时间缺失/无效/倒置/超过范围，或单字符车牌模糊查询时抛出。</exception>
    public static void Validate(
        TrafficDataQuery query,
        int maxPageSize = 100,
        int maxWindow = 10_000,
        int maxDays = 365,
        bool supportsCursor = false)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (maxPageSize <= 0 || maxWindow <= 0 || maxDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPageSize), "查询门禁配置必须为正数。");
        }

        var start = ParseChinaTime(query.StartTime, isEnd: false);
        var end = ParseChinaTime(query.EndTime, isEnd: true);
        if (end <= start)
        {
            throw new ArgumentException("结束时间必须晚于开始时间。", nameof(query));
        }

        if ((end - start).TotalDays > maxDays)
        {
            throw new ArgumentException($"查询时间范围不能超过 {maxDays} 天。", nameof(query));
        }

        if (query.PageNum < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(query.PageNum), "页码必须从 1 开始。");
        }

        if (query.PageSize < 1 || query.PageSize > maxPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query.PageSize), $"每页记录数必须在 1 到 {maxPageSize} 之间。");
        }

        var window = (long)query.PageNum * query.PageSize;
        var hasCursor = !string.IsNullOrWhiteSpace(query.PitId) && query.SearchAfter.Count > 0;
        if (window > maxWindow && (!supportsCursor || !hasCursor))
        {
            throw new ArgumentOutOfRangeException(
                nameof(query.PageNum), "深分页必须使用 API V3 的 PIT + search_after 游标。");
        }

        var plate = query.PlateNumber?.Trim();
        if (!string.IsNullOrEmpty(plate) && plate.Length < 2)
        {
            throw new ArgumentException("车牌模糊查询至少需要两个字符。", nameof(query.PlateNumber));
        }
    }

    private static DateTimeOffset ParseChinaTime(string? value, bool isEnd)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("时间范围为必填项。");
        }

        var text = value.Trim();
        if (Regex.IsMatch(text, "^\\d{10,13}$"))
        {
            var raw = long.Parse(text, CultureInfo.InvariantCulture);
            var millis = text.Length == 10 ? checked(raw * 1000) : raw;
            return DateTimeOffset.FromUnixTimeMilliseconds(millis);
        }

        if (text.EndsWith('Z') ||
            Regex.IsMatch(text, @"[+-]\\d{2}:?\\d{2}$"))
        {
            if (DateTimeOffset.TryParse(
                text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var offset))
            {
                return offset;
            }
        }

        if (!DateTime.TryParseExact(
            text, LocalFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            throw new ArgumentException(
                "无法解析时间；支持 yyyy-MM-dd HH:mm:ss、yyyy-MM-dd 或 epoch millis。");
        }

        var zone = ResolveChinaTimeZone();
        if (isEnd && text.Length == 10)
        {
            local = local.Date.AddDays(1).AddMilliseconds(-1);
        }

        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, zone.GetUtcOffset(unspecified));
    }

    private static TimeZoneInfo ResolveChinaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }
    }
}
