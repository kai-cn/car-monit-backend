/*
 * @description 验证大屏统计/预警 API 的真实路径、参数及旧系统查询语义。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Net;
using System.Text;
using CarMonit.Application.Traffic;
using CarMonit.Infrastructure.Traffic;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证大屏 V3 API 客户端契约。</summary>
[TestFixture]
public sealed class BigScreenV3ApiClientTests
{
    /// <summary>验证逃费统计传递 startDate/endDate 和可选机构、逃费类型。</summary>
    [Test]
    public async Task EscapeStats_UsesExistingV3RouteAndParameters()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(new FakeHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("[{\"escapedType\":\"10\",\"escapedTypeName\":\"入口少轴\",\"number\":12,\"escapedAmount\":1234.50}]"));
        }));

        var rows = await client.GetEscapeStatisticsAsync("2026-01-01", "2026-01-07", "org-1", "10");

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/bigscreen/stats/escape"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["startDate"], Is.EqualTo("2026-01-01"));
        Assert.That(query["endDate"], Is.EqualTo("2026-01-07"));
        Assert.That(query["orgId"], Is.EqualTo("org-1"));
        Assert.That(query["escapedType"], Is.EqualTo("10"));
        Assert.That(rows.Single().Number, Is.EqualTo(12));
        Assert.That(rows.Single().EscapedAmount, Is.EqualTo(1234.50m));
    }

    /// <summary>验证追缴统计端点不支持机构范围时必须拒绝。</summary>
    [Test]
    public void AuditStats_RejectsUnsupportedOrganizationScope()
    {
        var client = CreateClient(new FakeHandler((_, _) =>
            Task.FromResult(JsonResponse("{\"totalCount\":10}"))));

        Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetAuditStatisticsAsync("2026-01-01", "2026-01-07", orgCode: "030000011"));
    }

    /// <summary>验证堵漏增收月份输入归一成当月首日并保留 suo/zhan 统计口径。</summary>
    [Test]
    public async Task IncomeStats_NormalizesMonthAndQueryDateType()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(new FakeHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("[{\"orgName\":\"吉安东管理中心\",\"amount\":100.25,\"carNum\":4}]"));
        }));

        var rows = await client.GetIncomeStatisticsAsync(queryDateType: "zhan", startDate: "2026-03");

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/bigscreen/stats/income"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["queryDateType"], Is.EqualTo("zhan"));
        Assert.That(query["startDate"], Is.EqualTo("2026-03-01"));
        Assert.That(rows.Single().OrgName, Is.EqualTo("吉安东管理中心"));
        Assert.That(rows.Single().Amount, Is.EqualTo(100.25m));
    }

    /// <summary>验证预警 Top-N 接口保留最多 100 条的服务端约束。</summary>
    [Test]
    public async Task WarningTop_ClampsTopNToOneHundred()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(new FakeHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("[{\"roadCode\":\"G45\",\"sectionName\":\"G45 吉安段\",\"carNum\":99,\"rank\":1,\"rate\":\"100\"}]"));
        }));

        var rows = await client.GetWarningTopAsync("2026-01-01", "2026-01-07", 1000);

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/bigscreen/stats/warning-top"));
        Assert.That(ParseQuery(captured.RequestUri.Query)["topN"], Is.EqualTo("100"));
        Assert.That(rows.Single().Rank, Is.EqualTo(1));
    }

    /// <summary>验证收费站、门架和服务区抓拍类型哨兵会被拆成 captureType。</summary>
    [Test]
    public async Task WarningList_ExtractsCaptureSentinelsAndPreservesMultiValueCodes()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(new FakeHandler((request, _) =>
        {
            captured = request;
            return Task.FromResult(JsonResponse("[{\"carNo\":\"赣A12345\",\"status\":\"0\"}]"));
        }));

        var rows = await client.GetWarningListAsync(new BigScreenWarningQuery
        {
            RoadCode = "G45,G60",
            SectionCode = "S01,S02",
            GantryCode = "GantryCapture,123,456",
            TollCode = "StationCapture,T01",
            ServiceAreaCode = "ServiceAreaCapture,F01",
            CarNo = "赣A12",
            Limit = 500
        });

        Assert.That(captured!.RequestUri!.AbsolutePath, Is.EqualTo("/api/v1/bigscreen/warning/list"));
        var query = ParseQuery(captured.RequestUri.Query);
        Assert.That(query["roadCode"], Is.EqualTo("G45,G60"));
        Assert.That(query["sectionCode"], Is.EqualTo("S01,S02"));
        Assert.That(query["gantryCode"], Is.EqualTo("123,456"));
        Assert.That(query["tollCode"], Is.EqualTo("T01"));
        Assert.That(query["fwqbm"], Is.EqualTo("F01"));
        Assert.That(query["captureType"], Does.Contain("GantryCapture"));
        Assert.That(query["captureType"], Does.Contain("StationCapture"));
        Assert.That(query["captureType"], Does.Contain("ServiceAreaCapture"));
        Assert.That(query["carNo"], Is.EqualTo("赣A12"));
        Assert.That(query["limit"], Is.EqualTo("100"));
        Assert.That(rows, Has.Count.EqualTo(1));
    }

    /// <summary>验证大屏统计时间范围不超过 API 端 7 天窗口。</summary>
    [Test]
    public void BigScreenStats_RejectsDateWindowOverSevenDays()
    {
        var client = CreateClient(new FakeHandler((_, _) =>
            Task.FromResult(JsonResponse("[]"))));

        Assert.ThrowsAsync<ArgumentException>(async () =>
            await client.GetEscapeStatisticsAsync("2026-01-01", "2026-01-08"));
    }

    private static BigScreenV3ApiClient CreateClient(FakeHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:9902/") },
            Options.Create(new TrafficApiOptions
            {
                BaseUrl = "http://127.0.0.1:9902",
                InternalToken = "test-internal-token"
            }));

    private static HttpResponseMessage JsonResponse(string body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private static Dictionary<string, string> ParseQuery(string query) =>
        query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : string.Empty,
                StringComparer.Ordinal);

    private sealed class FakeHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
