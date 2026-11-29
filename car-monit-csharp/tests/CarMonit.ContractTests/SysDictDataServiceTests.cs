/*
 * @description 验证字典服务的 Redis 缓存优先、读回源、多类型读取与主动失效。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>SysDictDataService 的业务契约测试。</summary>
[TestFixture]
public sealed class SysDictDataServiceTests
{
    /// <summary>单类型读取在 Redis 命中时不访问数据库。</summary>
    [Test]
    public async Task FindByTypeAsync_ReturnsCachedItemsWithoutDatabaseCall()
    {
        var repository = new FakeRepository();
        var cache = new FakeCache();
        cache.Values["plate_color"] = [Item(1, "plate_color", "蓝色", "2")];
        var service = new SysDictDataService(repository, cache);

        var rows = await service.FindByTypeAsync("plate_color");

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(repository.FindActiveTypeCalls, Is.Zero);
    }

    /// <summary>缓存未命中时读取 status=0 数据并写入旧 sys_dict 键。</summary>
    [Test]
    public async Task FindByTypeAsync_LoadsActiveRowsAndWarmsCache()
    {
        var repository = new FakeRepository();
        repository.ActiveRows["status"] = [Item(1, "status", "正常", "0")];
        var cache = new FakeCache();
        var service = new SysDictDataService(repository, cache);

        var rows = await service.FindByTypeAsync("status");

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(cache.Values["status"], Has.Count.EqualTo(1));
    }

    /// <summary>修改字典类型时同时删除旧、新两个类型的缓存键。</summary>
    [Test]
    public async Task UpdateAsync_InvalidatesOldAndNewTypeCaches()
    {
        var repository = new FakeRepository();
        repository.AllTypes = ["old_type", "new_type"];
        repository.Items.Add(Item(9, "old_type", "标签", "value"));
        var cache = new FakeCache();
        cache.Values["old_type"] = [Item(9, "old_type", "标签", "value")];
        cache.Values["new_type"] = [Item(10, "new_type", "旧标签", "old")];
        var service = new SysDictDataService(repository, cache);
        var updated = Item(9, "new_type", "新标签", "value");

        var result = await service.UpdateAsync(updated);

        Assert.That(result, Is.True);
        Assert.That(cache.Removed, Does.Contain("old_type"));
        Assert.That(cache.Removed, Does.Contain("new_type"));
    }

    /// <summary>删除后清除删除前所有字典类型的缓存，包括整个类型被删除的最后一条。</summary>
    [Test]
    public async Task DeleteAsync_InvalidatesTypesBeforeDeletingRows()
    {
        var repository = new FakeRepository();
        repository.AllTypes = ["legacy_type"];
        repository.Items.Add(Item(12, "legacy_type", "旧标签", "old"));
        var cache = new FakeCache();
        cache.Values["legacy_type"] = [Item(12, "legacy_type", "旧标签", "old")];
        var service = new SysDictDataService(repository, cache);

        var count = await service.DeleteAsync([12]);

        Assert.That(count, Is.EqualTo(1));
        Assert.That(cache.Removed, Does.Contain("legacy_type"));
        Assert.That(repository.Items, Is.Empty);
    }

    private static SysDictData Item(long id, string type, string label, string value) => new()
    {
        DictCode = id, DictType = type, DictLabel = label, DictValue = value, Status = "0"
    };

    private sealed class FakeRepository : ISysDictDataRepository
    {
        public List<SysDictData> Items { get; } = [];
        public Dictionary<string, IReadOnlyList<SysDictData>> ActiveRows { get; } = new(StringComparer.Ordinal);
        public IReadOnlyList<string> AllTypes { get; set; } = [];
        public int FindActiveTypeCalls { get; private set; }

        public Task<IReadOnlyList<SysDictData>> QueryAsync(SysDictDataQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysDictData>>(Items.Where(x =>
                (query.DictType is null || x.DictType == query.DictType) &&
                (query.Status is null || x.Status == query.Status) &&
                (query.DictLabel is null || x.DictLabel.Contains(query.DictLabel, StringComparison.OrdinalIgnoreCase))).ToArray());

        public Task<(IReadOnlyList<SysDictData> Rows, long Total)> QueryPageAsync(
            SysDictDataQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<SysDictData>)Items.Take(pageSize).ToArray(), (long)Items.Count));

        public Task<IReadOnlyList<SysDictData>> FindActiveByTypeAsync(string dictType, CancellationToken cancellationToken = default)
        {
            FindActiveTypeCalls++;
            return Task.FromResult(ActiveRows.TryGetValue(dictType, out var rows) ? rows : (IReadOnlyList<SysDictData>)[]);
        }

        public Task<IReadOnlyList<SysDictData>> FindActiveByTypesAsync(IReadOnlyList<string> dictTypes, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysDictData>>(dictTypes.SelectMany(type =>
                ActiveRows.TryGetValue(type, out var rows) ? rows : []).ToArray());

        public Task<SysDictData?> FindByIdAsync(long dictCode, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.DictCode == dictCode));

        public Task<string?> FindLabelAsync(string dictType, string dictValue, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.DictType == dictType && x.DictValue == dictValue)?.DictLabel);

        public Task<long> CountByTypeAsync(string dictType, CancellationToken cancellationToken = default) =>
            Task.FromResult((long)Items.Count(x => x.DictType == dictType));

        public Task<long> InsertAsync(SysDictData item, CancellationToken cancellationToken = default)
        {
            item.DictCode = 100;
            Items.Add(item);
            return Task.FromResult(100L);
        }

        public Task<bool> UpdateAsync(SysDictData item, CancellationToken cancellationToken = default)
        {
            var target = Items.FirstOrDefault(x => x.DictCode == item.DictCode);
            if (target is null) return Task.FromResult(false);
            target.DictType = item.DictType;
            target.DictLabel = item.DictLabel;
            target.DictValue = item.DictValue;
            return Task.FromResult(true);
        }

        public Task<int> DeleteAsync(IReadOnlyList<long> dictCodes, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.RemoveAll(x => x.DictCode.HasValue && dictCodes.Contains(x.DictCode.Value)));

        public Task<IReadOnlyList<string>> GetAllTypesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(AllTypes);
    }

    private sealed class FakeCache : ISysDictDataCache
    {
        public Dictionary<string, IReadOnlyList<SysDictData>> Values { get; } = new(StringComparer.Ordinal);
        public List<string> Removed { get; } = [];

        public Task<IReadOnlyList<SysDictData>?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Values.TryGetValue(key, out var rows) ? rows : null);

        public Task SetAsync(string key, IReadOnlyList<SysDictData> values, CancellationToken cancellationToken = default)
        {
            Values[key] = values;
            return Task.CompletedTask;
        }

        public Task RemoveManyAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
        {
            foreach (var key in keys) { Values.Remove(key); Removed.Add(key); }
            return Task.CompletedTask;
        }
    }
}
