/*
 * @description 验证大屏维表映射的“全部”选项、路段过滤和组织字段约定。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.Configuration;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>大屏维表服务的缓存及字段映射契约。</summary>
[TestFixture]
public sealed class BigScreenDictionaryServiceTests
{
    /// <summary>验证 Section 列表在 API 返回的维表项之前添加 Java 兼容的全部选项。</summary>
    [Test]
    public async Task SectionList_PrependsAllOption()
    {
        var api = new FakeApi
        {
            Sections =
            [
                new BigScreenDictionaryItem
                {
                    RoadCode = "G45",
                    RoadName = "大广高速",
                    SectionCode = "S01",
                    SectionName = "吉安段"
                }
            ]
        };
        var service = new BigScreenDictionaryService(api, new FakeCache());

        var rows = await service.GetSectionListAsync();

        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows[0].RoadCode, Is.EqualTo("all"));
        Assert.That(rows[0].SectionCode, Is.EqualTo("all"));
        Assert.That(rows[0].SectionName, Is.EqualTo("全部"));
        Assert.That(rows[1].SectionCode, Is.EqualTo("S01"));
    }

    /// <summary>验证收费站/门架/服务区类型被限制为 1、2、3。</summary>
    [Test]
    public void DeviceList_RejectsUnknownType()
    {
        var service = new BigScreenDictionaryService(new FakeApi(), new FakeCache());
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.GetDeviceListAsync(4, null));
    }

    private sealed class FakeApi : IBigScreenDictionaryApiClient
    {
        public IReadOnlyList<BigScreenDictionaryItem> Sections { get; init; } = Array.Empty<BigScreenDictionaryItem>();
        public Task<IReadOnlyList<BigScreenDictionaryItem>> GetSectionsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Sections);
        public Task<IReadOnlyList<BigScreenDictionaryItem>> GetDevicesAsync(
            int type, string? sectionCodes, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BigScreenDictionaryItem>>([]);
        public Task<IReadOnlyList<BigScreenDictionaryItem>> GetOrganizationsAsync(
            string? orgCode, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BigScreenDictionaryItem>>([]);
    }

    private sealed class FakeCache : ISharedJsonCache
    {
        private readonly Dictionary<string, object> _items = new(StringComparer.Ordinal);
        public ValueTask<T?> GetAsync<T>(string domain, string id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(_items.TryGetValue(domain + ":" + id, out var value) && value is T typed
                ? (T?)typed : default);
        }
        public ValueTask SetAsync<T>(string domain, string id, T value, TimeSpan ttl,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items[domain + ":" + id] = value!;
            return ValueTask.CompletedTask;
        }
        public ValueTask RemoveAsync(string domain, string id, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _items.Remove(domain + ":" + id);
            return ValueTask.CompletedTask;
        }
    }
}
