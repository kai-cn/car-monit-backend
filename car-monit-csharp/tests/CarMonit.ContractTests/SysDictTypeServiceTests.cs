/*
 * @description 验证 SysDictType 的唯一性、事务改名和引用保护规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 Java SysDictTypeServiceImpl 的管理端规则。</summary>
[TestFixture]
public sealed class SysDictTypeServiceTests
{
    /// <summary>重复类型编码在数据库更新前拒绝。</summary>
    [Test]
    public void CreateAsync_RejectsDuplicateDictType()
    {
        var repository = new FakeRepository();
        repository.Items.Add(Item(1, "plate_color"));
        var service = CreateService(repository, new FakeCache(), new FakeVersions());

        Assert.ThrowsAsync<SysDictTypeConflictException>(async () =>
            await service.CreateAsync(Item(null, "plate_color")));
        Assert.That(repository.InsertCount, Is.Zero);
    }

    /// <summary>类型编码改变时调用单事务仓储并使旧、新 Redis 缓存失效。</summary>
    [Test]
    public async Task UpdateAsync_RenamesRelatedDictionaryAndInvalidatesCaches()
    {
        var repository = new FakeRepository();
        repository.Items.Add(Item(9, "old_type"));
        var cache = new FakeCache();
        cache.Values.Add("old_type");
        cache.Values.Add("new_type");
        var versions = new FakeVersions();
        var service = CreateService(repository, cache, versions);
        var update = Item(9, "new_type");

        var changed = await service.UpdateAsync(update);

        Assert.That(changed, Is.True);
        Assert.That(repository.RenameCalls, Is.EqualTo(1));
        Assert.That(repository.LastOldType, Is.EqualTo("old_type"));
        Assert.That(cache.Removed, Does.Contain("old_type"));
        Assert.That(cache.Removed, Does.Contain("new_type"));
        Assert.That(versions.Domains, Does.Contain("sysdict"));
    }

    /// <summary>类型仍有字典数据时拒绝删除并保持整批原子性。</summary>
    [Test]
    public void DeleteAsync_RejectsTypeStillInUse()
    {
        var repository = new FakeRepository();
        repository.Items.Add(Item(10, "vehicle_type"));
        repository.InUse = true;
        var service = CreateService(repository, new FakeCache(), new FakeVersions());

        Assert.ThrowsAsync<SysDictTypeInUseException>(async () =>
            await service.DeleteAsync([10]));

        Assert.That(repository.DeleteCalls, Is.EqualTo(1));
        Assert.That(repository.Items, Has.Count.EqualTo(1));
    }

    /// <summary>删除成功后使删除前所有字典类型缓存失效，并递增共享版本。</summary>
    [Test]
    public async Task DeleteAsync_InvalidatesTypesAndBumpsVersion()
    {
        var repository = new FakeRepository();
        repository.Items.Add(Item(10, "legacy_type"));
        var cache = new FakeCache();
        cache.Values.Add("legacy_type");
        var versions = new FakeVersions();
        var service = CreateService(repository, cache, versions);

        var deleted = await service.DeleteAsync([10]);

        Assert.That(deleted, Is.EqualTo(1));
        Assert.That(cache.Removed, Does.Contain("legacy_type"));
        Assert.That(versions.Domains, Does.Contain("sysdict"));
    }

    private static SysDictTypeService CreateService(FakeRepository repository, FakeCache cache, FakeVersions versions) =>
        new(repository, cache, versions, NullLogger<SysDictTypeService>.Instance);

    private static SysDictType Item(long? id, string type) => new()
    {
        DictId = id, DictName = type, DictType = type, Status = "0"
    };

    private sealed class FakeRepository : ISysDictTypeRepository
    {
        public List<SysDictType> Items { get; } = [];
        public bool InUse { get; set; }
        public int InsertCount { get; private set; }
        public int RenameCalls { get; private set; }
        public int DeleteCalls { get; private set; }
        public string? LastOldType { get; private set; }

        public Task<(IReadOnlyList<SysDictType> Rows, long Total)> QueryAsync(
            SysDictTypeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<SysDictType>)Items.Take(pageSize).ToArray(), (long)Items.Count));

        public Task<IReadOnlyList<SysDictType>> FindAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysDictType>>(Items.ToArray());

        public Task<SysDictType?> FindByIdAsync(long dictId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.DictId == dictId));

        public Task<SysDictType?> FindByTypeAsync(string dictType, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.DictType == dictType));

        public Task<bool> ExistsTypeAsync(string dictType, long? exceptDictId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Any(item => item.DictType == dictType && item.DictId != exceptDictId));

        public Task<long> InsertAsync(SysDictType item, CancellationToken cancellationToken = default)
        {
            InsertCount++;
            item.DictId = 99;
            Items.Add(item);
            return Task.FromResult(99L);
        }

        public Task<bool> UpdateAndRenameDataAsync(SysDictType item, string oldType, CancellationToken cancellationToken = default)
        {
            RenameCalls++;
            LastOldType = oldType;
            var existing = Items.FirstOrDefault(x => x.DictId == item.DictId);
            if (existing is null) return Task.FromResult(false);
            existing.DictType = item.DictType;
            existing.DictName = item.DictName;
            return Task.FromResult(true);
        }

        public Task<int> DeleteIfUnusedAsync(IReadOnlyList<long> dictIds, CancellationToken cancellationToken = default)
        {
            DeleteCalls++;
            if (InUse) throw new SysDictTypeInUseException("type in use");
            return Task.FromResult(Items.RemoveAll(item => item.DictId.HasValue && dictIds.Contains(item.DictId.Value)));
        }
    }

    private sealed class FakeCache : ISysDictDataCache
    {
        public HashSet<string> Values { get; } = new(StringComparer.Ordinal);
        public List<string> Removed { get; } = [];

        public Task<IReadOnlyList<SysDictData>?> GetAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SysDictData>?>(null);

        public Task SetAsync(string key, IReadOnlyList<SysDictData> values, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RemoveManyAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
        {
            foreach (var key in keys) { Values.Remove(key); Removed.Add(key); }
            return Task.CompletedTask;
        }
    }

    private sealed class FakeVersions : IDictVersionService
    {
        public List<string> Domains { get; } = [];
        public Task<long> BumpAsync(string domain, CancellationToken cancellationToken = default)
        {
            Domains.Add(domain);
            return Task.FromResult((long)Domains.Count);
        }
    }
}
