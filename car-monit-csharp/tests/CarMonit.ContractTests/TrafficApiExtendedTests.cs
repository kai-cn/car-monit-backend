/*
 * @description 验证分组统计、异步导出提交、状态轮询和流式下载的 API 契约。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CarMonit.Application.Traffic;
using CarMonit.Infrastructure.Traffic;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖大屏统计和大表异步导出 HTTP 适配。</summary>
[TestFixture]
public sealed class TrafficApiExtendedTests
{
    /// <summary>验证统计请求将通用维度筛选传给 API aggregation endpoint。</summary>
    [Test]
    public async Task Aggregation_UsesGroupByApiAndReturnsCounts()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"message\":\"ok\",\"type\":\"snapshot\",\"groupBy\":\"roadcode\",\"data\":{\"G45\":12,\"G60\":8}}"));
        });
        var client = CreateAggregationClient(handler);

        var result = await client.AggregateAsync(new TrafficAggregationQuery
        {
            Table = TrafficDataTable.Snapshot,
            StartTime = "2026-01-01 00:00:00",
            EndTime = "2026-01-31 23:59:59",
            GroupBy = "roadcode",
            TopN = 10,
            FuzzyFields = new Dictionary<string, string> { ["orgname"] = "吉安" }
        });

        Assert.That(captured!.Method, Is.EqualTo(HttpMethod.Get));
        Assert.That(captured.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/large/stats/group"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["type"], Is.EqualTo("snapshot"));
        Assert.That(query["groupBy"], Is.EqualTo("roadcode"));
        Assert.That(query["topN"], Is.EqualTo("10"));
        Assert.That(query["fuzzyFields.orgname"], Is.EqualTo("吉安"));
        Assert.That(result.Counts["G45"], Is.EqualTo(12));
        Assert.That(result.Counts["G60"], Is.EqualTo(8));
    }

    /// <summary>验证异步导出使用 POST 且提交请求只发送一次，不触发客户端自动重试。</summary>
    [Test]
    public async Task ExportSubmit_UsesV3RequestAndCreatesTask()
    {
        HttpRequestMessage? captured = null;
        string? body = null;
        var callCount = 0;
        var handler = new FakeMessageHandler(async (request, cancellationToken) =>
        {
            captured = request;
            callCount++;
            body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse("{\"code\":200,\"message\":\"导出任务已提交\",\"type\":\"snapshot\",\"mode\":\"display\",\"taskId\":\"exp-123\"}");
        });
        var client = CreateExportClient(handler);

        var task = await client.SubmitAsync(new TrafficExportRequest
        {
            Table = TrafficDataTable.Snapshot,
            StartTime = "2026-01-01 00:00:00",
            EndTime = "2026-01-02 23:59:59",
            Mode = "display",
            Fields = ["platenumber", "snapshottime"],
            Purpose = "大屏查询导出",
            FuzzyFields = new Dictionary<string, string>
            {
                ["platenumber"] = "赣A12",
                ["orgname"] = "吉安"
            }
        });

        Assert.That(captured!.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(captured.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/large/export/submit"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["type"], Is.EqualTo("snapshot"));
        Assert.That(query["mode"], Is.EqualTo("display"));
        using var json = JsonDocument.Parse(body!);
        Assert.That(json.RootElement.GetProperty("fields")[0].GetString(), Is.EqualTo("platenumber"));
        Assert.That(json.RootElement.GetProperty("fuzzyFields.platenumber").GetString(), Is.EqualTo("赣A12"));
        Assert.That(json.RootElement.GetProperty("fuzzyFields.orgname").GetString(), Is.EqualTo("吉安"));
        Assert.That(captured.Headers.GetValues("X-Internal-Token").Single(), Is.EqualTo("test-internal-token"));
        Assert.That(task.TaskId, Is.EqualTo("exp-123"));
        Assert.That(callCount, Is.EqualTo(1));
    }

    /// <summary>验证导出状态轮询解析进度和完成时间。</summary>
    [Test]
    public async Task ExportStatus_MapsTaskProgress()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"status\":\"done\",\"totalExported\":700000,\"filePartCount\":1,\"submitTime\":1767225600000,\"endTime\":1767229200000,\"mode\":\"full\",\"type\":\"fee\",\"totalRows\":700000}"));
        });
        var client = CreateExportClient(handler);

        var status = await client.GetStatusAsync("exp-123");

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/large/export/status/exp-123"));
        Assert.That(status.Status, Is.EqualTo("done"));
        Assert.That(status.TotalExported, Is.EqualTo(700000));
        Assert.That(status.Mode, Is.EqualTo("full"));
        Assert.That(status.Type, Is.EqualTo("fee"));
    }

    /// <summary>验证文件下载保留流式响应生命周期，不把 gzip 文件缓冲到内存。</summary>
    [Test]
    public async Task ExportDownload_ReturnsOwnedStreamingResponse()
    {
        var handler = new FakeMessageHandler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("gzip-placeholder"))
            };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
            {
                FileName = "\"exp-123.csv.gz\""
            };
            return Task.FromResult(response);
        });
        var client = CreateExportClient(handler);

        using var download = await client.DownloadAsync("exp-123");
        using var reader = new StreamReader(download.Content, Encoding.UTF8);
        var content = await reader.ReadToEndAsync();

        Assert.That(download.FileName, Is.EqualTo("exp-123.csv.gz"));
        Assert.That(download.ContentType, Is.EqualTo("application/gzip"));
        Assert.That(content, Is.EqualTo("gzip-placeholder"));
        Assert.That(download.ContentLength, Is.EqualTo(16));
    }

    /// <summary>验证未授权时 full 导出被默认拒绝。</summary>
    [Test]
    public void FullExport_IsDeniedUntilApprovalPolicyIsMigrated()
    {
        var policy = new DenyUnapprovedFullExportPolicy();
        var request = new TrafficExportRequest
        {
            Table = TrafficDataTable.Trail,
            StartTime = "2026-01-01 00:00:00",
            EndTime = "2026-01-02 23:59:59",
            Mode = "full"
        };

        Assert.Throws<UnauthorizedAccessException>(() => policy.EnsureApprovedAsync(request));
    }

    /// <summary>验证 full 导出模式和任务 ID 中不允许包含任意路径内容。</summary>
    [Test]
    public void ExportClient_RejectsInvalidTaskIdAndUnsupportedMode()
    {
        var client = CreateExportClient(new FakeMessageHandler((_, _) =>
            Task.FromResult(JsonResponse("{\"code\":200}"))));
        Assert.ThrowsAsync<ArgumentException>(async () => await client.GetStatusAsync("../secret"));
        Assert.ThrowsAsync<ArgumentException>(async () => await client.SubmitAsync(new TrafficExportRequest
        {
            Table = TrafficDataTable.Snapshot,
            StartTime = "2026-01-01 00:00:00",
            EndTime = "2026-01-02 23:59:59",
            Mode = "wildcard"
        }));
    }

    private static TrafficAggregationApiClient CreateAggregationClient(FakeMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:9902/") },
            Options.Create(CreateOptions()),
            NullLogger<TrafficAggregationApiClient>.Instance);

    private static TrafficExportApiClient CreateExportClient(FakeMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:9902/") },
            Options.Create(CreateOptions()));

    private static TrafficApiOptions CreateOptions() => new()
    {
        BaseUrl = "http://127.0.0.1:9902",
        InternalToken = "test-internal-token"
    };

    private static HttpResponseMessage JsonResponse(string content) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };

    private static Dictionary<string, string> ParseQuery(string query) =>
        query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty,
                StringComparer.Ordinal);

    private sealed class FakeMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
