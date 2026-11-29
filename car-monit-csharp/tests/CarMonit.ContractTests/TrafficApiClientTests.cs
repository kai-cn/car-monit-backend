/*
 * @description 验证 backend 调用 car-monit-api 的路由、查询参数、服务间令牌和响应映射。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies NUnit 5、Microsoft.Extensions.Options、HttpClient
 */
using System.Net;
using System.Text;
using System.Text.Json;
using CarMonit.Application.Traffic;
using CarMonit.Infrastructure.Traffic;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证后台数据访问层与 API 的 HTTP 契约保持一致。</summary>
[TestFixture]
public sealed class TrafficApiClientTests
{
    /// <summary>验证抓拍查询保留 applyTime1/2 与六类常用过滤参数。</summary>
    [Test]
    public async Task SnapshotQuery_UsesExistingApiParameterNames()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"msg\":\"查询成功\",\"total\":1,\"rows\":[{\"platenumber\":\"赣A12345\"}]}"));
        });
        var client = CreateClient(handler);

        var result = await client.QueryAsync(TrafficDataTable.Snapshot, CreateQuery());

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.Method, Is.EqualTo(HttpMethod.Get));
        Assert.That(captured.RequestUri!.AbsolutePath, Is.EqualTo("/base/snapshotflow/list"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["applyTime1"], Is.EqualTo("2026-01-01 00:00:00"));
        Assert.That(query["applyTime2"], Is.EqualTo("2026-01-02 23:59:59"));
        Assert.That(query["platenumber"], Is.EqualTo("赣A12"));
        Assert.That(query["orgname"], Is.EqualTo("吉安"));
        Assert.That(query["sectionname"], Is.EqualTo("东线"));
        Assert.That(query["roadname"], Is.EqualTo("G45"));
        Assert.That(query["gantryname"], Is.EqualTo("吉安东门架"));
        Assert.That(query["tollname"], Is.EqualTo("吉安收费站"));
        Assert.That(query["pageNum"], Is.EqualTo("1"));
        Assert.That(query["pageSize"], Is.EqualTo("20"));
        Assert.That(captured.Headers.GetValues("X-Internal-Token").Single(), Is.EqualTo("test-internal-token"));
        Assert.That(result.Total, Is.EqualTo(1));
        Assert.That(result.Rows, Has.Count.EqualTo(1));
    }

    /// <summary>验证收费查询使用 inApplyTime1/2 和 vehicleplate，不改写颜色枚举码。</summary>
    [Test]
    public async Task FeeQuery_UsesFeeSpecificTimeAndPlateFields()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"msg\":\"查询成功\",\"total\":0,\"rows\":[]}"));
        });
        var client = CreateClient(handler);
        var query = CreateQuery() with
        {
            PlateNumber = "赣B21E85_0",
            ColorCode = "0",
            OrgName = null,
            SectionName = null,
            RoadName = null,
            GantryName = null,
            TollName = null
        };

        await client.QueryAsync(TrafficDataTable.Fee, query);

        var values = ParseQuery(captured!.RequestUri!.Query);
        Assert.That(captured.RequestUri.AbsolutePath, Is.EqualTo("/base/feerecords/list"));
        Assert.That(values["inApplyTime1"], Is.EqualTo(query.StartTime));
        Assert.That(values["inApplyTime2"], Is.EqualTo(query.EndTime));
        Assert.That(values["vehicleplate"], Is.EqualTo("赣B21E85_0"));
        Assert.That(values["plateColor"], Is.EqualTo("0"));
    }

    /// <summary>验证带维度筛选的轨迹查询转发到 API 统一模糊查询接口。</summary>
    [Test]
    public async Task TrailQueryWithDimensions_UsesUnifiedFuzzyFields()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"message\":\"ok\",\"data\":[{\"envehicleid\":\"赣A12345\"}]}"));
        });
        var client = CreateClient(handler);

        var result = await client.QueryAsync(TrafficDataTable.Trail, CreateQuery());

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/unified/trail/list"));
        var values = ParseQuery(captured.RequestUri.Query);
        Assert.That(values["startTime"], Is.EqualTo("2026-01-01 00:00:00"));
        Assert.That(values["endTime"], Is.EqualTo("2026-01-02 23:59:59"));
        Assert.That(values["fuzzyFields.platenumber"], Is.EqualTo("赣A12"));
        Assert.That(values["fuzzyFields.orgname"], Is.EqualTo("吉安"));
        Assert.That(result.Rows, Has.Count.EqualTo(1));
    }

    /// <summary>验证按车牌查历史轨迹时使用 API 专用优化路由。</summary>
    [Test]
    public async Task TrailQueryByPlate_UsesJavaBackendSysUtilEndpoint()
    {
        HttpRequestMessage? captured = null;
        var handler = new FakeMessageHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("{\"code\":200,\"message\":\"ok\",\"data\":[]}"));
        });
        var client = CreateClient(handler);
        var query = CreateQuery() with
        {
            PlateNumber = "赣A12345",
            OrgName = null,
            SectionName = null,
            RoadName = null,
            GantryName = null,
            TollName = null
        };

        await client.QueryAsync(TrafficDataTable.Trail, query);

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/base/sysutil/carTrackQueryByCarNo"));
        var values = ParseQuery(captured.RequestUri.Query);
        Assert.That(values["carNo"], Is.EqualTo("赣A12345"));
        Assert.That(values["applyTime1"], Is.EqualTo(query.StartTime));
        Assert.That(values["applyTime2"], Is.EqualTo(query.EndTime));
        Assert.That(values.ContainsKey("startTime"), Is.False);
    }

    /// <summary>验证 V3 深分页使用 POST JSON、PIT 和 search_after，而不是增加 OFFSET。</summary>
    [Test]
    public async Task CursorQuery_UsesV3PitAndSearchAfterContract()
    {
        HttpRequestMessage? captured = null;
        string? capturedBody = null;
        var handler = new FakeMessageHandler(async (request, cancellationToken) =>
        {
            captured = request;
            capturedBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse("{\"code\":200,\"message\":\"ok\",\"rows\":[{\"platenumber\":\"赣A12345\"}],\"total\":0,\"hasMore\":true,\"pitId\":\"pit-next\",\"searchAfter\":[1767225600000,\"id-1\"],\"tookMs\":12}");
        });
        var client = CreateClient(handler);
        using var document = JsonDocument.Parse("[1767225600000,\"id-0\"]");
        var query = CreateQuery() with
        {
            OrgName = null,
            SectionName = null,
            RoadName = null,
            GantryName = null,
            TollName = null,
            DimensionCodes = new Dictionary<string, IReadOnlyList<string>>
            {
                ["orgcode"] = ["030000011"]
            },
            PageNum = 1000,
            PitId = "pit-current",
            SearchAfter = document.RootElement.EnumerateArray().Select(value => value.Clone()).ToArray(),
            KeepPit = true,
            NeedTotal = false
        };

        var result = await client.QueryWithCursorAsync(TrafficDataTable.Snapshot, query);

        Assert.That(captured!.Method, Is.EqualTo(HttpMethod.Post));
        Assert.That(captured.RequestUri!.AbsolutePath, Is.EqualTo("/api/v3/traffic/list"));
        using var payload = JsonDocument.Parse(capturedBody!);
        Assert.That(payload.RootElement.GetProperty("table").GetString(), Is.EqualTo("snapshot"));
        Assert.That(payload.RootElement.GetProperty("pitId").GetString(), Is.EqualTo("pit-current"));
        Assert.That(payload.RootElement.GetProperty("keepPit").GetBoolean(), Is.True);
        Assert.That(payload.RootElement.GetProperty("needTotal").GetBoolean(), Is.False);
        Assert.That(payload.RootElement.GetProperty("dimensionCodes").GetProperty("orgcode")[0].GetString(), Is.EqualTo("030000011"));
        Assert.That(result.HasMore, Is.True);
        Assert.That(result.PitId, Is.EqualTo("pit-next"));
        Assert.That(result.SearchAfter, Has.Count.EqualTo(2));
    }

    /// <summary>验证无时间范围、超长窗口、单字符车牌及无游标深分页会被拒绝。</summary>
    [Test]
    public void QueryWindowValidator_RejectsUnboundedOrUnsafeRequests()
    {
        Assert.That(() => TrafficQueryWindowValidator.Validate(CreateQuery() with { EndTime = "" }),
            Throws.TypeOf<ArgumentException>());
        Assert.That(() => TrafficQueryWindowValidator.Validate(CreateQuery() with
        {
            StartTime = "2025-01-01 00:00:00",
            EndTime = "2026-01-02 00:00:00"
        }), Throws.TypeOf<ArgumentException>());
        Assert.That(() => TrafficQueryWindowValidator.Validate(CreateQuery() with { PlateNumber = "赣" }),
            Throws.TypeOf<ArgumentException>());
        Assert.That(() => TrafficQueryWindowValidator.Validate(CreateQuery() with
        {
            PageNum = 501,
            PageSize = 20
        }), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private static TrafficApiClient CreateClient(FakeMessageHandler handler)
    {
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://127.0.0.1:9902/")
        };
        var options = Options.Create(new TrafficApiOptions
        {
            BaseUrl = "http://127.0.0.1:9902",
            InternalToken = "test-internal-token"
        });
        return new TrafficApiClient(client, options, NullLogger<TrafficApiClient>.Instance);
    }

    private static TrafficDataQuery CreateQuery() => new()
    {
        StartTime = "2026-01-01 00:00:00",
        EndTime = "2026-01-02 23:59:59",
        PlateNumber = "赣A12",
        OrgName = "吉安",
        SectionName = "东线",
        RoadName = "G45",
        GantryName = "吉安东门架",
        TollName = "吉安收费站"
    };

    private static HttpResponseMessage JsonResponse(string content) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };

    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty,
                StringComparer.Ordinal);
    }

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
