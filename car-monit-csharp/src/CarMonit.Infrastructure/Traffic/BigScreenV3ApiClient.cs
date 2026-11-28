/*
 * @description 实现 backend 到 car-monit-api V3 大屏统计与实时预警 HTTP 契约。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies ASP.NET Core HttpClientFactory、System.Text.Json
 */
using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using CarMonit.Application.Traffic;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Traffic;

/// <summary>访问 API V3 大屏预聚合统计与 ES 预警查询。</summary>
/// <param name="httpClient">由 HttpClientFactory 创建的 API 客户端。</param>
/// <param name="options">API 服务地址、服务间令牌与超时配置。</param>
public sealed class BigScreenV3ApiClient(
    HttpClient httpClient,
    IOptions<TrafficApiOptions> options) : IBigScreenV3ApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly TrafficApiOptions _options = options.Value;

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenEscapeStat>> GetEscapeStatisticsAsync(
        string? startDate = null, string? endDate = null, string? orgId = null,
        string? escapedType = null, CancellationToken cancellationToken = default)
    {
        var range = NormalizeDateRange(startDate, endDate, 7);
        var parameters = new Dictionary<string, string>
        {
            ["startDate"] = range.Start,
            ["endDate"] = range.End
        };
        Add(parameters, "orgId", orgId);
        Add(parameters, "escapedType", escapedType);
        return GetArrayAsync<BigScreenEscapeStat>(_options.BigScreenEscapePath, parameters, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<BigScreenAuditStat> GetAuditStatisticsAsync(
        string? startDate = null, string? endDate = null,
        string? orgId = null, string? orgCode = null,
        CancellationToken cancellationToken = default)
    {
        RejectUnsupportedScope(orgId, orgCode, null);
        var range = NormalizeDateRange(startDate, endDate, 7);
        return GetObjectAsync<BigScreenAuditStat>(
            _options.BigScreenAuditPath,
            new Dictionary<string, string> { ["startDate"] = range.Start, ["endDate"] = range.End },
            cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenIncomeStat>> GetIncomeStatisticsAsync(
        string? queryDateType = null, string? startDate = null,
        string? applyTime1 = null, string? applyTime2 = null,
        string? orgId = null, string? orgCode = null, string? escapedType = null,
        CancellationToken cancellationToken = default)
    {
        RejectUnsupportedScope(orgId, orgCode, escapedType);
        var parameters = new Dictionary<string, string>();
        Add(parameters, "queryDateType",
            string.IsNullOrWhiteSpace(queryDateType) ? "suo" : queryDateType.Trim());
        Add(parameters, "startDate", NormalizeMonthStart(startDate));
        if (!string.IsNullOrWhiteSpace(applyTime1) || !string.IsNullOrWhiteSpace(applyTime2))
        {
            var range = NormalizeDateRange(applyTime1, applyTime2, 365);
            parameters["applyTime1"] = range.Start;
            parameters["applyTime2"] = range.End;
        }

        return GetArrayAsync<BigScreenIncomeStat>(_options.BigScreenIncomePath, parameters, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenWarningTop>> GetWarningTopAsync(
        string? startTime = null, string? endTime = null, int topN = 10,
        CancellationToken cancellationToken = default)
    {
        var range = NormalizeDateRange(startTime, endTime, 7);
        return GetArrayAsync<BigScreenWarningTop>(
            _options.BigScreenWarningTopPath,
            new Dictionary<string, string>
            {
                ["startTime"] = range.Start,
                ["endTime"] = range.End,
                ["topN"] = (topN <= 0 ? 10 : Math.Min(topN, 100)).ToString(CultureInfo.InvariantCulture)
            },
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<JsonElement>> GetWarningListAsync(
        BigScreenWarningQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var captureTypes = new HashSet<string>(StringComparer.Ordinal);
        AddCaptureTypes(captureTypes, query.CaptureType);
        var tollCode = StripSentinel(query.TollCode, captureTypes);
        var gantryCode = StripSentinel(query.GantryCode, captureTypes);
        var serviceAreaCode = StripSentinel(query.ServiceAreaCode, captureTypes);
        var plate = query.CarNo?.Trim();
        if (!string.IsNullOrEmpty(plate) && plate.Length < 2)
        {
            throw new ArgumentException("车牌模糊查询至少需要两个字符。", nameof(query.CarNo));
        }

        var parameters = new Dictionary<string, string>();
        Add(parameters, "roadCode", query.RoadCode);
        Add(parameters, "sectionCode", query.SectionCode);
        Add(parameters, "tollCode", tollCode);
        Add(parameters, "gantryCode", gantryCode);
        Add(parameters, "fwqbm", serviceAreaCode);
        Add(parameters, "escapedType", query.EscapedType);
        Add(parameters, "carNo", plate);
        Add(parameters, "captureType", captureTypes.Count == 0 ? null : string.Join(',', captureTypes));
        parameters["limit"] = (query.Limit <= 0 ? 100 : Math.Min(query.Limit, 100))
            .ToString(CultureInfo.InvariantCulture);
        return await GetArrayAsync<JsonElement>(
            _options.BigScreenWarningListPath, parameters, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> GetArrayAsync<T>(
        string path, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(path, parameters, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        var rows = root.ValueKind == JsonValueKind.Array
            ? root
            : root.ValueKind == JsonValueKind.Object &&
              root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
                ? data
                : default;
        if (rows.ValueKind != JsonValueKind.Array)
        {
            throw new TrafficApiException("car-monit-api 大屏接口未返回 JSON 数组。");
        }

        return rows.EnumerateArray().Select(item => item.Deserialize<T>(JsonOptions)!).ToArray();
    }

    private async Task<T> GetObjectAsync<T>(
        string path, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(path, parameters, cancellationToken).ConfigureAwait(false);
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
        {
            root = data;
        }

        return root.Deserialize<T>(JsonOptions)
            ?? throw new TrafficApiException("car-monit-api 大屏对象响应为空。");
    }

    private async Task<JsonDocument> SendAsync(
        string path, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken)
    {
        var query = string.Join("&", parameters.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        var relative = path.TrimStart('/') + (parameters.Count == 0 ? "" : $"?{query}");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(relative, UriKind.Relative));
        if (!string.IsNullOrWhiteSpace(_options.InternalToken))
        {
            request.Headers.TryAddWithoutValidation("X-Internal-Token", _options.InternalToken);
        }

        var traceId = Activity.Current?.TraceId.ToString();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            request.Headers.TryAddWithoutValidation("X-Trace-Id", traceId);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.StatsReadTimeoutMs);
        try
        {
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var code = ReadInt(document.RootElement, "code");
                var message = ReadString(document.RootElement, "message");
                document.Dispose();
                throw new TrafficApiException(
                    message ?? $"car-monit-api 大屏查询失败（HTTP {(int)response.StatusCode}）。",
                    (int)response.StatusCode,
                    code);
            }

            return document;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw new TrafficApiException(
                $"car-monit-api 大屏查询超时（{_options.StatsReadTimeoutMs}ms）。",
                innerException: exception);
        }
        catch (HttpRequestException exception)
        {
            throw new TrafficApiException("无法连接 car-monit-api 大屏 V3 服务。", innerException: exception);
        }
    }

    private static (string Start, string End) NormalizeDateRange(string? start, string? end, int maxDays)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow, ResolveChinaTimeZone()).DateTime);
        var from = string.IsNullOrWhiteSpace(start) ? today.AddDays(-6) : ParseDate(start);
        var to = string.IsNullOrWhiteSpace(end) ? today : ParseDate(end);
        if (from > to)
        {
            throw new ArgumentException("开始时间不能晚于结束时间。");
        }

        if (to.DayNumber - from.DayNumber + 1 > maxDays)
        {
            throw new ArgumentException($"该统计接口时间范围不能超过 {maxDays} 天。");
        }

        return (
            from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    private static DateOnly ParseDate(string value)
    {
        var text = value.Trim();
        if (text.Length == 7 &&
            DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var month))
        {
            return month;
        }

        if (DateOnly.TryParseExact(text, ["yyyy-MM-dd", "yyyy/M/d", "yyyy/M/dd"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        if (DateTime.TryParseExact(text, ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime))
        {
            return DateOnly.FromDateTime(dateTime);
        }

        throw new ArgumentException("日期格式无效，支持 yyyy-MM-dd 或 yyyy-MM-dd HH:mm:ss。");
    }

    private static string? NormalizeMonthStart(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var trimmed = value.Trim();
        return trimmed.Length == 7 ? trimmed + "-01" : trimmed;
    }

    private static void RejectUnsupportedScope(string? orgId, string? orgCode, string? escapedType)
    {
        if (!string.IsNullOrWhiteSpace(orgId) || !string.IsNullOrWhiteSpace(orgCode) ||
            !string.IsNullOrWhiteSpace(escapedType))
        {
            throw new ArgumentException(
                "当前 car-monit-api V3 统计端点不支持该机构/类型范围；为避免跨机构数据泄露，已拒绝请求。");
        }
    }

    private static string? StripSentinel(string? value, HashSet<string> captureTypes)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var remaining = new List<string>();
        foreach (var item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IsCaptureType(item))
            {
                captureTypes.Add(item);
            }
            else
            {
                remaining.Add(item);
            }
        }

        return remaining.Count == 0 ? null : string.Join(',', remaining);
    }

    private static void AddCaptureTypes(HashSet<string> target, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        foreach (var item in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!IsCaptureType(item))
            {
                throw new ArgumentException("captureType 只允许 StationCapture/GantryCapture/ServiceAreaCapture。");
            }

            target.Add(item);
        }
    }

    private static bool IsCaptureType(string value) =>
        value is "StationCapture" or "GantryCapture" or "ServiceAreaCapture";

    private static void Add(IDictionary<string, string> values, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values[key] = value.Trim();
        }
    }

    private static int? ReadInt(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) &&
        value.TryGetInt32(out var number) ? number : null;

    private static string? ReadString(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;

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
