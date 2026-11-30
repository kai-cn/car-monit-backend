/*
 * @description 调用 car-monit-api 的配置路由读取 Section/Toll/Gantry/FWQ/Org 小型维表。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Diagnostics;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.BigScreen;

/// <summary>car-monit-api 大屏维表 HTTP 客户端。</summary>
/// <param name="httpClient">由 HttpClientFactory 创建的 API HTTP 客户端。</param>
/// <param name="paths">经真实 car-monit-api Controller 确认后的路由配置。</param>
/// <param name="trafficOptions">共享 API 服务间认证和根地址选项。</param>
public sealed class BigScreenDictionaryApiClient(
    HttpClient httpClient,
    IOptions<BigScreenDictionaryOptions> paths,
    IOptions<CarMonit.Infrastructure.Traffic.TrafficApiOptions> trafficOptions) : IBigScreenDictionaryApiClient
{
    private readonly BigScreenDictionaryOptions _paths = paths.Value;
    private readonly CarMonit.Infrastructure.Traffic.TrafficApiOptions _traffic = trafficOptions.Value;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenDictionaryItem>> GetSectionsAsync(
        CancellationToken cancellationToken = default) =>
        SendAsync(_paths.SectionListPath, null, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenDictionaryItem>> GetDevicesAsync(
        int type, string? sectionCodes, CancellationToken cancellationToken = default)
    {
        var path = type switch
        {
            1 => _paths.TollListPath,
            2 => _paths.GantryListPath,
            3 => _paths.ServiceAreaListPath,
            _ => throw new ArgumentOutOfRangeException(nameof(type), "设备维表类型只支持 1 收费站、2 门架和 3 服务区。")
        };
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(sectionCodes) &&
            !sectionCodes.Contains("section_all", StringComparison.Ordinal))
        {
            query["sectionCodeList"] = sectionCodes.Trim();
        }

        return SendAsync(path, query, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenDictionaryItem>> GetOrganizationsAsync(
        string? orgCode, CancellationToken cancellationToken = default)
    {
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(orgCode))
        {
            query["orgCode"] = orgCode.Trim();
        }

        return SendAsync(_paths.OrganizationListPath, query, cancellationToken);
    }

    private async Task<IReadOnlyList<BigScreenDictionaryItem>> SendAsync(
        string path, IReadOnlyDictionary<string, string>? parameters, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException(
                "BigScreenDictionaryApi 路径未配置。必须先核实 car-monit-api 对应维表 Controller 路由再启用字典功能。");
        }
        if (!path.StartsWith("/", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("BigScreenDictionaryApi 路径必须为同源绝对路径，不能指定外部主机。");
        }
        if (_paths.ReadTimeoutMs <= 0)
        {
            throw new InvalidOperationException("BigScreenDictionaryApi:ReadTimeoutMs 必须为正数。");
        }

        var queryString = parameters is null || parameters.Count == 0
            ? ""
            : "?" + string.Join("&", parameters.Select(pair =>
                $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path.TrimStart('/') + queryString, UriKind.Relative));
        if (!string.IsNullOrWhiteSpace(_traffic.InternalToken))
        {
            request.Headers.TryAddWithoutValidation("X-Internal-Token", _traffic.InternalToken);
        }
        var traceId = Activity.Current?.TraceId.ToString();
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            request.Headers.TryAddWithoutValidation("X-Trace-Id", traceId);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_paths.ReadTimeoutMs);
        try
        {
            using var response = await httpClient.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"car-monit-api 维表接口返回 HTTP {(int)response.StatusCode}。");
            }

            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("code", out var code) &&
                code.TryGetInt32(out var codeValue) && codeValue != 200)
            {
                var message = root.TryGetProperty("msg", out var msg) && msg.ValueKind == JsonValueKind.String
                    ? msg.GetString()
                    : "未提供错误消息";
                throw new InvalidOperationException($"car-monit-api 维表查询失败（code={codeValue}）：{message}");
            }

            var rows = root.ValueKind == JsonValueKind.Array
                ? root
                : root.ValueKind == JsonValueKind.Object &&
                  root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
                    ? data
                    : root.ValueKind == JsonValueKind.Object &&
                      root.TryGetProperty("rows", out var rowElement) && rowElement.ValueKind == JsonValueKind.Array
                        ? rowElement
                        : default;
            if (rows.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("car-monit-api 维表响应不是 JSON 数组。");
            }

            return rows.EnumerateArray()
                .Select(item => item.Deserialize<BigScreenDictionaryItem>(JsonOptions))
                .Where(item => item is not null)
                .Cast<BigScreenDictionaryItem>()
                .ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw new InvalidOperationException("car-monit-api 维表查询超时。", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new InvalidOperationException("无法连接 car-monit-api 维表接口。", exception);
        }
    }
}
