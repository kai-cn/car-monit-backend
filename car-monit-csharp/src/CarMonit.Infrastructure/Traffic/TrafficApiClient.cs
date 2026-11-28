/**
 * @description 按 Java backend 与 car-monit-api 的真实 HTTP 契约查询三张大表。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies ASP.NET Core HttpClientFactory、System.Text.Json
 */
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CarMonit.Application.Traffic;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Traffic;

/// <summary>
/// 调用 car-monit-api 的 HTTP 查询客户端。
/// </summary>
/// <param name="httpClient">由 HttpClientFactory 创建、已配置 API 根地址的客户端。</param>
/// <param name="options">API 超时、服务间令牌和分页边界配置。</param>
/// <param name="logger">用于记录不含查询内容的调用错误。</param>
/// <remarks>
/// backend 只负责组织请求并消费结果；查询路由与存储选择由 API 内部完成。
/// 该类不访问 GaussDB/Elasticsearch，也不缓存流水明细。
/// </remarks>
public sealed class TrafficApiClient(
    HttpClient httpClient,
    IOptions<TrafficApiOptions> options,
    ILogger<TrafficApiClient> logger) : ITrafficDataApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly TrafficApiOptions _options = options.Value;

    /// <inheritdoc/>
    public Task<TrafficApiPage> QueryAsync(
        TrafficDataTable table,
        TrafficDataQuery query,
        CancellationToken cancellationToken = default)
    {
        TrafficQueryWindowValidator.Validate(
            query, _options.MaxPageSize, _options.MaxWindow, _options.MaxDays);

        var parameters = new List<KeyValuePair<string, string>>();
        string path;
        var timeout = table == TrafficDataTable.Trail
            ? TimeSpan.FromMilliseconds(_options.TrailReadTimeoutMs)
            : TimeSpan.FromMilliseconds(_options.ListReadTimeoutMs);

        switch (table)
        {
            case TrafficDataTable.Snapshot:
                path = _options.SnapshotListPath;
                Add(parameters, "applyTime1", query.StartTime);
                Add(parameters, "applyTime2", query.EndTime);
                Add(parameters, "platenumber", query.PlateNumber);
                AddDimensions(parameters, query);
                break;

            case TrafficDataTable.Fee:
                path = _options.FeeListPath;
                Add(parameters, "inApplyTime1", query.StartTime);
                Add(parameters, "inApplyTime2", query.EndTime);
                Add(parameters, "vehicleplate", query.PlateNumber);
                Add(parameters, "plateColor", query.ColorCode);
                AddDimensions(parameters, query);
                break;

            case TrafficDataTable.Trail:
                if (HasDimensionFilters(query))
                {
                    path = _options.UnifiedTrailListPath;
                    Add(parameters, "startTime", query.StartTime);
                    Add(parameters, "endTime", query.EndTime);
                    AddFuzzy(parameters, "platenumber", query.PlateNumber);
                    AddFuzzyDimensions(parameters, query);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(query.PlateNumber))
                    {
                        throw new ArgumentException(
                            "历史轨迹按车牌查询时必须提供车牌号。", nameof(query));
                    }

                    path = _options.TrailByCarNoPath;
                    Add(parameters, "carNo", query.PlateNumber);
                    Add(parameters, "startTime", query.StartTime);
                    Add(parameters, "endTime", query.EndTime);
                }
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(table), table, "未知数据表类型。");
        }

        Add(parameters, "pageNum", query.PageNum.ToString(CultureInfo.InvariantCulture));
        Add(parameters, "pageSize", query.PageSize.ToString(CultureInfo.InvariantCulture));
        return SendAsync(HttpMethod.Get, BuildUri(path, parameters), body: null, timeout, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<TrafficApiPage> QueryWithCursorAsync(
        TrafficDataTable table,
        TrafficDataQuery query,
        CancellationToken cancellationToken = default)
    {
        TrafficQueryWindowValidator.Validate(
            query, _options.MaxPageSize, _options.MaxWindow, _options.MaxDays, supportsCursor: true);

        if (HasDimensionFilters(query) && query.DimensionCodes.Count == 0)
        {
            throw new ArgumentException(
                "V3 深分页接口只接收维度编码；请先由共享码表把名称解析为 orgcode/sectioncode/roadcode/gantrycode/tollcode。",
                nameof(query));
        }

        var body = new V3TrafficQueryBody
        {
            Table = table switch
            {
                TrafficDataTable.Snapshot => "snapshot",
                TrafficDataTable.Fee => "fee",
                TrafficDataTable.Trail => "trail",
                _ => throw new ArgumentOutOfRangeException(nameof(table), table, "未知数据表类型。")
            },
            StartTime = query.StartTime,
            EndTime = query.EndTime,
            DimensionCodes = query.DimensionCodes,
            Plate = query.PlateNumber,
            ColorCode = query.ColorCode,
            PageSize = query.PageSize,
            PageNum = query.PageNum,
            SearchAfter = query.SearchAfter,
            PitId = query.PitId,
            KeepPit = query.KeepPit,
            NeedTotal = query.NeedTotal
        };

        return SendAsync(
            HttpMethod.Post,
            BuildUri(_options.V3TrafficPath, Array.Empty<KeyValuePair<string, string>>()),
            body,
            TimeSpan.FromMilliseconds(table == TrafficDataTable.Trail
                ? _options.TrailReadTimeoutMs
                : _options.ListReadTimeoutMs),
            cancellationToken);
    }

    private async Task<TrafficApiPage> SendAsync(
        HttpMethod method,
        Uri requestUri,
        object? body,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(method, requestUri);
                if (body is not null)
                {
                    request.Content = JsonContent.Create(body, options: JsonOptions);
                }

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
                timeoutSource.CancelAfter(timeout);
                using var response = await httpClient.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, timeoutSource.Token);

                if (IsTransient(response.StatusCode) && attempt < _options.RetryCount)
                {
                    logger.LogWarning(
                        "car-monit-api 查询暂时失败，HTTP {StatusCode}，第 {Attempt} 次重试",
                        (int)response.StatusCode,
                        attempt + 1);
                    await Task.Delay(_options.RetryBackoffMs, cancellationToken);
                    continue;
                }

                await using var stream = await response.Content.ReadAsStreamAsync(timeoutSource.Token);
                using var document = await JsonDocument.ParseAsync(
                    stream, cancellationToken: timeoutSource.Token);

                if (!response.IsSuccessStatusCode)
                {
                    throw new TrafficApiException(
                        $"car-monit-api 返回 HTTP {(int)response.StatusCode}。",
                        (int)response.StatusCode);
                }

                return ParsePage(document.RootElement, requestUri.AbsolutePath);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException exception) when (attempt < _options.RetryCount)
            {
                logger.LogWarning(
                    "car-monit-api 查询超时，第 {Attempt} 次重试；超时 {TimeoutMs}ms",
                    attempt + 1,
                    timeout.TotalMilliseconds);
                await Task.Delay(_options.RetryBackoffMs, cancellationToken);
            }
            catch (OperationCanceledException exception)
            {
                throw new TrafficApiException(
                    $"car-monit-api 查询超时（{timeout.TotalMilliseconds:0}ms）。",
                    innerException: exception);
            }
            catch (HttpRequestException exception) when (attempt < _options.RetryCount)
            {
                logger.LogWarning(
                    "car-monit-api 查询连接异常，第 {Attempt} 次重试：{ErrorType}",
                    attempt + 1,
                    exception.GetType().Name);
                await Task.Delay(_options.RetryBackoffMs, cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                throw new TrafficApiException(
                    "无法连接 car-monit-api，请检查服务地址和网络连通性。",
                    innerException: exception);
            }
        }
    }

    private static TrafficApiPage ParsePage(JsonElement root, string path)
    {
        var code = ReadInt(root, "code") ?? 200;
        var message = ReadString(root, "message") ?? ReadString(root, "msg");
        if (code != 200)
        {
            throw new TrafficApiException(
                $"car-monit-api 业务请求失败（code={code}）：{message ?? "未提供错误描述"}",
                businessCode: code);
        }

        var data = root.TryGetProperty("data", out var dataElement)
            ? dataElement
            : default;
        var rowsElement = root.TryGetProperty("rows", out var rows)
            ? rows
            : data;

        if (rowsElement.ValueKind == JsonValueKind.Object &&
            rowsElement.TryGetProperty("rows", out var nestedRows))
        {
            rowsElement = nestedRows;
        }

        var resultRows = rowsElement.ValueKind == JsonValueKind.Array
            ? rowsElement.EnumerateArray().Select(item => item.Clone()).ToArray()
            : Array.Empty<JsonElement>();

        var total = ReadLong(root, "total")
            ?? (data.ValueKind == JsonValueKind.Object ? ReadLong(data, "total") : null)
            ?? resultRows.LongLength;

        var searchAfter = root.TryGetProperty("searchAfter", out var after) &&
                          after.ValueKind == JsonValueKind.Array
            ? after.EnumerateArray().Select(item => item.Clone()).ToArray()
            : Array.Empty<JsonElement>();

        return new TrafficApiPage
        {
            Code = code,
            Message = message,
            Rows = resultRows,
            Total = total,
            HasMore = ReadBool(root, "hasMore") ?? false,
            PitId = ReadString(root, "pitId"),
            SearchAfter = searchAfter,
            TookMs = ReadLong(root, "tookMs"),
            DataSource = ReadString(root, "dataSource")
        };
    }

    private static Uri BuildUri(string path, IEnumerable<KeyValuePair<string, string>> parameters)
    {
        var safePath = path.StartsWith('/') ? path[1..] : path;
        var query = string.Join("&", parameters.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        return string.IsNullOrEmpty(query) ? new Uri(safePath, UriKind.Relative) : new Uri($"{safePath}?{query}", UriKind.Relative);
    }

    private static void Add(List<KeyValuePair<string, string>> values, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values.Add(new KeyValuePair<string, string>(key, value.Trim()));
        }
    }

    private static void AddDimensions(List<KeyValuePair<string, string>> values, TrafficDataQuery query)
    {
        Add(values, "orgname", query.OrgName);
        Add(values, "sectionname", query.SectionName);
        Add(values, "roadname", query.RoadName);
        Add(values, "gantryname", query.GantryName);
        Add(values, "tollname", query.TollName);
    }

    private static void AddFuzzy(List<KeyValuePair<string, string>> values, string field, string? value) =>
        Add(values, $"fuzzyFields.{field}", value);

    private static void AddFuzzyDimensions(List<KeyValuePair<string, string>> values, TrafficDataQuery query)
    {
        AddFuzzy(values, "orgname", query.OrgName);
        AddFuzzy(values, "sectionname", query.SectionName);
        AddFuzzy(values, "roadname", query.RoadName);
        AddFuzzy(values, "gantryname", query.GantryName);
        AddFuzzy(values, "tollname", query.TollName);
    }

    private static bool HasDimensionFilters(TrafficDataQuery query) =>
        !string.IsNullOrWhiteSpace(query.OrgName) ||
        !string.IsNullOrWhiteSpace(query.SectionName) ||
        !string.IsNullOrWhiteSpace(query.RoadName) ||
        !string.IsNullOrWhiteSpace(query.GantryName) ||
        !string.IsNullOrWhiteSpace(query.TollName);

    private static bool IsTransient(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    private static int? ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : null;

    private static long? ReadLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : null;

    private static bool? ReadBool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private sealed class V3TrafficQueryBody
    {
        public string Table { get; init; } = "";
        public string StartTime { get; init; } = "";
        public string EndTime { get; init; } = "";
        public IReadOnlyDictionary<string, IReadOnlyList<string>> DimensionCodes { get; init; } =
            new Dictionary<string, IReadOnlyList<string>>();
        public string? Plate { get; init; }
        public string? ColorCode { get; init; }
        public int PageSize { get; init; }
        public int PageNum { get; init; }
        public IReadOnlyList<JsonElement> SearchAfter { get; init; } = Array.Empty<JsonElement>();
        public string? PitId { get; init; }
        public bool KeepPit { get; init; }
        public bool NeedTotal { get; init; }
    }
}
