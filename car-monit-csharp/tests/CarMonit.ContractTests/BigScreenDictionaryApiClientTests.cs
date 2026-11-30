/*
 * @description 验证大屏维表客户端只调用显式配置的 car-monit-api 路由及查询参数。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Net;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.BigScreen;
using CarMonit.Infrastructure.Traffic;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>大屏维表 HTTP adapter 的协议契约。</summary>
[TestFixture]
public sealed class BigScreenDictionaryApiClientTests
{
    /// <summary>验证维表 endpoint 由真实 API Controller 路由配置驱动，并保留 sectionCodeList。</summary>
    [Test]
    public async Task GetDevices_UsesConfiguredPathAndSectionFilter()
    {
        HttpRequestMessage? captured = null;
        var client = new BigScreenDictionaryApiClient(
            new HttpClient(new FakeHandler((request, _) =>
            {
                captured = request;
                return Task.FromResult(JsonResponse(
                    "{\"code\":200,\"rows\":[{\"code\":\"G100\",\"name\":\"吉安东门架\",\"sectionCode\":\"S01\"}]}"));
            }))
            {
                BaseAddress = new Uri("http://127.0.0.1:9902/")
            },
            Options.Create(new BigScreenDictionaryOptions
            {
                GantryListPath = "/dictionary/gantry/list"
            }),
            Options.Create(new TrafficApiOptions
            {
                BaseUrl = "http://127.0.0.1:9902",
                InternalToken = "internal-test"
            }));

        var rows = await client.GetDevicesAsync(2, "S01,S02");

        Assert.That(captured!.Method, Is.EqualTo(HttpMethod.Get));
        Assert.That(captured.RequestUri!.AbsolutePath, Is.EqualTo("/dictionary/gantry/list"));
        Assert.That(ParseQuery(captured.RequestUri.Query)["sectionCodeList"], Is.EqualTo("S01,S02"));
        Assert.That(captured.Headers.GetValues("X-Internal-Token").Single(), Is.EqualTo("internal-test"));
        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0].Code, Is.EqualTo("G100"));
        Assert.That(rows[0].SectionCode, Is.EqualTo("S01"));
    }

    /// <summary>验证维表路径没有确认配置时 fail-closed，不调用猜测路由。</summary>
    [Test]
    public void GetSections_RejectsUnconfiguredPath()
    {
        var client = new BigScreenDictionaryApiClient(
            new HttpClient(new FakeHandler((_, _) => Task.FromResult(JsonResponse("[]"))))
            {
                BaseAddress = new Uri("http://127.0.0.1:9902/")
            },
            Options.Create(new BigScreenDictionaryOptions()),
            Options.Create(new TrafficApiOptions()));

        Assert.ThrowsAsync<InvalidOperationException>(async () => await client.GetSectionsAsync());
    }

    /// <summary>验证设备类别非法时不构造任何 API URL。</summary>
    [Test]
    public void GetDevices_RejectsUnsupportedDeviceType()
    {
        var client = new BigScreenDictionaryApiClient(
            new HttpClient(new FakeHandler((_, _) => Task.FromResult(JsonResponse("[]"))))
            {
                BaseAddress = new Uri("http://127.0.0.1:9902/")
            },
            Options.Create(new BigScreenDictionaryOptions()),
            Options.Create(new TrafficApiOptions()));

        Assert.Throws<ArgumentOutOfRangeException>(() => client.GetDevicesAsync(9, null));
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static Dictionary<string, string> ParseQuery(string query) =>
        query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                pair => Uri.UnescapeDataString(pair[0]),
                pair => pair.Length > 1 ? Uri.UnescapeDataString(pair[1]) : "",
                StringComparer.Ordinal);

    private sealed class FakeHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
