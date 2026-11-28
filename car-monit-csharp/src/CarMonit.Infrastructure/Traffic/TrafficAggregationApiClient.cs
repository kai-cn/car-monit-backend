/*
 * @description 调用 car-monit-api 的大表分组统计接口，保留 API 内部的 ES/预聚合路由。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies ASP.NET Core HttpClientFactory、System.Text.Json
 */
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using CarMonit.Application.Traffic;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Traffic;

/// <summary>car-monit-api 分组统计 HTTP 客户端。</summary>
/// <param name="httpClient">由 HttpClientFactory 创建的 API 客户端。</param>
/// <param name="options">API 根地址、令牌和超时配置。</param>
/// <param name="logger">结构化日志记录器，不记录原始筛选值。</param>
public sealed class TrafficAggregationApiClient(
    HttpClient httpClient,
    IOptions<TrafficApiOptions> options,
    ILogger<TrafficAggregationApiClient> logger) : ITrafficAggregationApiClient
{
    private readonly TrafficApiOptions _options = options.Value;

    /// <inheritdoc/>
    public async Task<TrafficAggregationResult> AggregateAsync(
        TrafficAggregationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (string.IsNullOrWhiteSpace(query.GroupBy))
        {
            throw new ArgumentException("统计分组字段不能为空。", nameof(query));
        }

        if (query.TopN <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(query.TopN), "TopN 必须大于零。");
        }

        if (query.FuzzyFields.Keys.Any(key => key is not
            ("platenumber" or "orgname" or "sectionname" or "roadname" or "gantryname" or "tollname")))
        {
            throw new ArgumentException("统计只接受已定义的车牌和五类维度筛选字段。", nameof(query));
        }

        TrafficQueryWindowValidator.Validate(new TrafficDataQuery
        {
            StartTime = query.StartTime,
            EndTime = query.EndTime,
            PageNum = 1,
            PageSize = 1,
            PlateNumber = query.FuzzyFields.GetValueOrDefault("platenumber")
        }, maxPageSize: _options.MaxPageSize, maxWindow: _options.MaxWindow, maxDays: _options.MaxDays);

        var parameters = new List<KeyValuePair<string, string>>
        {
            new("type", ToApiTable(query.Table)),
            new("startTime", query.StartTime),
            new("endTime", query.EndTime),
            new("groupBy", query.GroupBy),
            new("topN", query.TopN.ToString(CultureInfo.InvariantCulture))
        };

        Add(parameters, "countField", query.CountField);
        foreach (var field in query.FuzzyFields)
        {
            Add(parameters, $"fuzzyFields.{field.Key}", field.Value);
        }

        var queryString = string.Join("&", parameters.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        var path = _options.StatsGroupPath.TrimStart('/');
        var uri = new Uri($"{path}?{queryString}", UriKind.Relative);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!string.IsNullOrWhiteSpace(_options.InternalToken))
        {
            request.Headers.TryAddWithoutValidation("X-Internal-Token", _options.InternalToken);
        }

        var traceId = Activity.Current?.TraceId.ToString();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            request.Headers.TryAddWithoutValidation("X-Trace-Id", traceId);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(TimeSpan.FromMilliseconds(_options.StatsReadTimeoutMs));

        try
        {
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeoutSource.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new TrafficApiException(
                    $"car-monit-api 统计接口返回 HTTP {(int)response.StatusCode}。",
                    (int)response.StatusCode);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutSource.Token);
            using var document = await JsonDocument.ParseAsync(
                stream, cancellationToken: timeoutSource.Token);
            var root = document.RootElement;
            var code = root.TryGetProperty("code", out var codeValue) &&
                       codeValue.TryGetInt32(out var parsedCode) ? parsedCode : 200;
            var message = root.TryGetProperty("message", out var messageValue) &&
                          messageValue.ValueKind == JsonValueKind.String
                ? messageValue.GetString()
                : null;

            if (code != 200)
            {
                throw new TrafficApiException(
                    $"car-monit-api 分组统计失败（code={code}）：{message ?? "无错误说明"}",
                    businessCode: code);
            }

            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                throw new TrafficApiException("car-monit-api 分组统计响应缺少 data 对象。");
            }

            var counts = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var property in data.EnumerateObject())
            {
                if (!property.Value.TryGetInt64(out var count))
                {
                    throw new TrafficApiException("car-monit-api 分组统计响应包含非整数计数。");
                }

                counts[property.Name] = count;
            }

            var took = root.TryGetProperty("tookMs", out var tookValue) &&
                       tookValue.TryGetInt64(out var tookMs) ? tookMs : (long?)null;
            return new TrafficAggregationResult
            {
                Table = query.Table,
                GroupBy = query.GroupBy,
                Counts = counts,
                TookMs = took
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw new TrafficApiException("car-monit-api 统计查询超时。", innerException: exception);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning("car-monit-api 统计查询连接失败：{ErrorType}", exception.GetType().Name);
            throw new TrafficApiException("无法连接 car-monit-api 统计接口。", innerException: exception);
        }
    }

    private static string ToApiTable(TrafficDataTable table) => table switch
    {
        TrafficDataTable.Snapshot => "snapshot",
        TrafficDataTable.Fee => "fee",
        TrafficDataTable.Trail => "trail",
        _ => throw new ArgumentOutOfRangeException(nameof(table), table, "未知统计数据表。")
    };

    private static void Add(
        ICollection<KeyValuePair<string, string>> values,
        string key,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values.Add(new KeyValuePair<string, string>(key, value.Trim()));
        }
    }
}
