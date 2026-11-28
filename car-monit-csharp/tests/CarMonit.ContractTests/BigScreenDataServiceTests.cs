/*
 * @description 验证大屏缓存按权限范围隔离，并在 API 503 时仅回退 TTL 内快照。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Traffic;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证大屏服务的 L1/L2 缓存隔离和 stale 降级。</summary>
[TestFixture]
public sealed class BigScreenDataServiceTests
{
    /// <summary>验证同一范围命中缓存，不同权限范围不共享同一个统计结果。</summary>
    [Test]
    public async Task StatisticsCache_IsolatedByPermissionScope()
    {
        var api = new FakeBigScreenApi();
        var service = CreateService(api, new FakeSharedCache());
        await service.GetEscapeStatisticsAsync("tenant-a");
        await service.GetEscapeStatisticsAsync("tenant-a");
        await service.GetEscapeStatisticsAsync("tenant-b");

        Assert.That(api.EscapeCalls, Is.EqualTo(2));
    }

    /// <summary>验证 API 503 时只返回仍处于 stale TTL 内的实时预警快照。</summary>
    [Test]
    public async Task WarningList_ReturnsStaleSnapshotWhenApiIsUnavailable()
    {
        var api = new FakeBigScreenApi();
        var service = CreateService(api, new FakeSharedCache());
        var query = new BigScreenWarningQuery { RoadCode = "G45", Limit = 10 };

        var first = await service.GetWarningListAsync("tenant-a", query);
        await Task.Delay(TimeSpan.FromSeconds(6));
        api.WarningError = new TrafficApiException("ES unavailable", httpStatusCode: 503);
        var second = await service.GetWarningListAsync("tenant-a", query);

        Assert.That(first, Has.Count.EqualTo(1));
        Assert.That(second, Has.Count.EqualTo(1));
        Assert.That(api.WarningCalls, Is.EqualTo(2));
    }

    private static BigScreenDataService CreateService(FakeBigScreenApi api, FakeSharedCache cache) =>
        new(api, cache, new MemoryCache(new MemoryCacheOptions()),
            NullLogger<BigScreenDataService>.Instance);

    private sealed class FakeSharedCache : ISharedJsonCache
    {
        private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);

        public ValueTask<T?> GetAsync<T>(
            string domain, string id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(
                _values.TryGetValue(domain + ":" + id, out var value) && value is T typed
                    ? (T?)typed
                    : default);
        }

        public ValueTask SetAsync<T>(
            string domain, string id, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values[domain + ":" + id] = value!;
            return ValueTask.CompletedTask;
        }

        public ValueTask RemoveAsync(
            string domain, string id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Remove(domain + ":" + id);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeBigScreenApi : IBigScreenV3ApiClient
    {
        public int EscapeCalls { get; private set; }
        public int WarningCalls { get; private set; }
        public TrafficApiException? WarningError { get; set; }

        public Task<IReadOnlyList<BigScreenEscapeStat>> GetEscapeStatisticsAsync(
            string? startDate = null, string? endDate = null, string? orgId = null,
            string? escapedType = null, CancellationToken cancellationToken = default)
        {
            EscapeCalls++;
            IReadOnlyList<BigScreenEscapeStat> rows =
                [new BigScreenEscapeStat { EscapedType = "10", Number = 2 }];
            return Task.FromResult(rows);
        }

        public Task<BigScreenAuditStat> GetAuditStatisticsAsync(
            string? startDate = null, string? endDate = null, string? orgId = null,
            string? orgCode = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<BigScreenIncomeStat>> GetIncomeStatisticsAsync(
            string? queryDateType = null, string? startDate = null,
            string? applyTime1 = null, string? applyTime2 = null,
            string? orgId = null, string? orgCode = null, string? escapedType = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<BigScreenWarningTop>> GetWarningTopAsync(
            string? startTime = null, string? endTime = null, int topN = 10,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<System.Text.Json.JsonElement>> GetWarningListAsync(
            BigScreenWarningQuery query, CancellationToken cancellationToken = default)
        {
            WarningCalls++;
            if (WarningError is not null)
            {
                throw WarningError;
            }

            using var document = System.Text.Json.JsonDocument.Parse("[{\"carNo\":\"赣A12345\"}]");
            IReadOnlyList<System.Text.Json.JsonElement> rows =
                document.RootElement.EnumerateArray().Select(item => item.Clone()).ToArray();
            return Task.FromResult(rows);
        }
    }
}
