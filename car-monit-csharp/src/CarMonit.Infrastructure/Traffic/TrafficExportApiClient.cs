/*
 * @description 通过 API 异步导出三表，提交任务不重试，文件下载采用响应流透传。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies ASP.NET Core HttpClientFactory、System.Text.Json
 */
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using CarMonit.Application.Traffic;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.Traffic;

/// <summary>car-monit-api 异步导出客户端。</summary>
/// <param name="httpClient">由 HttpClientFactory 创建的 API 客户端。</param>
/// <param name="options">API 地址、凭据和导出超时配置。</param>
public sealed class TrafficExportApiClient(
    HttpClient httpClient,
    IOptions<TrafficApiOptions> options) : ITrafficExportApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly TrafficApiOptions _options = options.Value;

    /// <inheritdoc/>
    public async Task<TrafficExportTask> SubmitAsync(
        TrafficExportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateExportRequest(request);

        var query = BuildQuery(new Dictionary<string, string>
        {
            ["type"] = ToApiTable(request.Table),
            ["startTime"] = request.StartTime,
            ["endTime"] = request.EndTime,
            ["mode"] = request.Mode
        });
        var body = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["fields"] = request.Fields,
            ["purpose"] = request.Purpose
        };
        foreach (var field in request.FuzzyFields)
        {
            body[$"fuzzyFields.{field.Key}"] = field.Value;
        }

        using var message = new HttpRequestMessage(
            HttpMethod.Post,
            BuildRelativeUri(_options.ExportSubmitPath, query))
        {
            Content = System.Net.Http.Json.JsonContent.Create(body, options: JsonOptions)
        };
        AddInternalHeaders(message);
        using var timeout = CreateTimeout(cancellationToken, _options.ExportSubmitTimeoutMs);

        using var response = await httpClient.SendAsync(
            message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        using var document = await ReadJsonAsync(response, timeout.Token);
        var root = document.RootElement;
        var code = ReadInt(root, "code") ?? (int)response.StatusCode;
        var taskId = ReadString(root, "taskId");
        if (!response.IsSuccessStatusCode || code != 200 || string.IsNullOrWhiteSpace(taskId))
        {
            throw new TrafficApiException(
                $"car-monit-api 导出任务提交失败（HTTP {(int)response.StatusCode}, code={code}）。",
                (int)response.StatusCode,
                code == (int)response.StatusCode ? null : code);
        }

        return new TrafficExportTask
        {
            TaskId = taskId,
            Code = code,
            Message = ReadString(root, "message"),
            Type = ReadString(root, "type"),
            Mode = ReadString(root, "mode")
        };
    }

    /// <inheritdoc/>
    public async Task<TrafficExportTaskStatus> GetStatusAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ValidateTaskId(taskId);
        var uri = BuildRelativeUri(
            $"{_options.ExportStatusPath.TrimEnd('/')}/{Uri.EscapeDataString(taskId)}",
            query: null);
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        AddInternalHeaders(request);
        using var timeout = CreateTimeout(cancellationToken, _options.ExportStatusTimeoutMs);
        using var response = await httpClient.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        using var document = await ReadJsonAsync(response, timeout.Token);
        var root = document.RootElement;
        var code = ReadInt(root, "code") ?? (int)response.StatusCode;
        if (!response.IsSuccessStatusCode || code != 200)
        {
            throw new TrafficApiException(
                $"car-monit-api 导出状态查询失败（HTTP {(int)response.StatusCode}, code={code}）。",
                (int)response.StatusCode,
                code == (int)response.StatusCode ? null : code);
        }

        return new TrafficExportTaskStatus
        {
            Status = ReadString(root, "status") ?? "unknown",
            TotalExported = ReadLong(root, "totalExported"),
            FilePartCount = ReadInt(root, "filePartCount"),
            SubmitTime = ReadLong(root, "submitTime"),
            EndTime = ReadLong(root, "endTime"),
            Mode = ReadString(root, "mode"),
            Type = ReadString(root, "type"),
            TotalRows = ReadLong(root, "totalRows"),
            Error = ReadString(root, "error")
        };
    }

    /// <inheritdoc/>
    public async Task<TrafficExportDownload> DownloadAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ValidateTaskId(taskId);
        var path = $"{_options.ExportDownloadPath.TrimEnd('/')}/{Uri.EscapeDataString(taskId)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildRelativeUri(path, query: null));
        AddInternalHeaders(request);
        var timeout = CreateTimeout(cancellationToken, _options.ExportDownloadTimeoutMs);
        HttpResponseMessage? response = null;
        try
        {
            response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                response.Dispose();
                throw new TrafficApiException(
                    $"car-monit-api 导出文件下载失败（HTTP {status}）。",
                    status);
            }

            var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var fileName = GetSafeFileName(response.Content.Headers.ContentDisposition, taskId);
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/gzip";
            var length = response.Content.Headers.ContentLength;
            var download = new TrafficExportDownload(stream, fileName, contentType, length, response, timeout);
            response = null; // 下载对象接管响应及超时令牌生命周期。
            timeout = null!;
            return download;
        }
        finally
        {
            response?.Dispose();
            timeout?.Dispose();
        }
    }

    private void ValidateExportRequest(TrafficExportRequest request)
    {
        if (!string.Equals(request.Mode, "display", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.Mode, "full", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("导出模式仅支持 display 或 full。", nameof(request.Mode));
        }

        if (request.FuzzyFields.Keys.Any(key => key is not
            ("platenumber" or "vehicleplate" or "carNo" or "plateColor" or "plate_color" or
             "orgname" or "sectionname" or "roadname" or "gantryname" or "tollname" or
             "orgcode" or "sectioncode" or "roadcode" or "gantrycode" or "gantryid" or "tollcode")))
        {
            throw new ArgumentException("导出筛选字段不在已支持的白名单中。", nameof(request.FuzzyFields));
        }

        var plate = request.FuzzyFields
            .Where(pair => pair.Key is "platenumber" or "vehicleplate" or "carNo")
            .Select(pair => pair.Value)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        TrafficQueryWindowValidator.Validate(new TrafficDataQuery
        {
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            PlateNumber = plate,
            PageNum = 1,
            PageSize = 1
        }, maxPageSize: _options.MaxPageSize, maxWindow: _options.MaxWindow, maxDays: _options.MaxDays);
    }

    private void AddInternalHeaders(HttpRequestMessage request)
    {
        if (!string.IsNullOrWhiteSpace(_options.InternalToken))
        {
            request.Headers.TryAddWithoutValidation("X-Internal-Token", _options.InternalToken);
        }

        var traceId = Activity.Current?.TraceId.ToString();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            request.Headers.TryAddWithoutValidation("X-Trace-Id", traceId);
        }
    }

    private static CancellationTokenSource CreateTimeout(CancellationToken cancellationToken, int timeoutMs)
    {
        if (timeoutMs <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutMs));
        }

        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(timeoutMs);
        return source;
    }

    private static async Task<JsonDocument> ReadJsonAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private static Uri BuildRelativeUri(string path, IReadOnlyDictionary<string, string>? query)
    {
        var queryString = query is null
            ? ""
            : string.Join("&", query.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        var relative = path.TrimStart('/');
        return new Uri(string.IsNullOrEmpty(queryString) ? relative : $"{relative}?{queryString}", UriKind.Relative);
    }

    private static Dictionary<string, string> BuildQuery(IDictionary<string, string> values) =>
        new(values, StringComparer.Ordinal);

    private static string GetSafeFileName(ContentDispositionHeaderValue? disposition, string taskId)
    {
        var supplied = disposition?.FileNameStar ?? disposition?.FileName;
        var candidate = string.IsNullOrWhiteSpace(supplied)
            ? $"{taskId}.csv.gz"
            : supplied.Trim().Trim('"');
        var safe = Path.GetFileName(candidate);
        return string.IsNullOrWhiteSpace(safe) ? $"{taskId}.csv.gz" : safe;
    }

    private static void ValidateTaskId(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) ||
            taskId.Length > 128 ||
            taskId.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_')))
        {
            throw new ArgumentException("导出任务 ID 格式无效。", nameof(taskId));
        }
    }

    private static string ToApiTable(TrafficDataTable table) => table switch
    {
        TrafficDataTable.Snapshot => "snapshot",
        TrafficDataTable.Fee => "fee",
        TrafficDataTable.Trail => "trail",
        _ => throw new ArgumentOutOfRangeException(nameof(table), table, "未知导出数据表。")
    };

    private static int? ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : null;

    private static long? ReadLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : null;

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
