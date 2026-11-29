/*
 * @description 验证 SysConfig 的键唯一性、内置项保护和 Redis 缓存一致性。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 Java SysConfigServiceImpl 的业务约束。</summary>
[TestFixture]
public sealed class SysConfigServiceTests
{
    /// <summary>缓存未命中时从 MySQL 回源并写入相同 Java key。</summary>
    [Test]
    public async Task GetValueByKeyAsync_LoadsFromRepositoryAndWarmsCache()
    {
        var repository = new FakeRepository();
        repository.Configs.Add(NewConfig(1, "site.name", "演示平台"));
        var cache = new FakeCache();
        var service = CreateService(repository, cache);

        var value = await service.GetValueByKeyAsync("site.name");

        Assert.That(value, Is.EqualTo("演示平台"));
        Assert.That(cache.Values["site.name"], Is.EqualTo("演示平台"));
    }

    /// <summary>配置键名冲突时不写入数据库。</summary>
    [Test]
    public void CreateAsync_RejectsDuplicateConfigKey()
    {
        var repository = new FakeRepository();
        repository.Configs.Add(NewConfig(1, "site.name", "现有值"));
        var service = CreateService(repository, new FakeCache());

        Assert.ThrowsAsync<SysConfigConflictException>(async () =>
            await service.CreateAsync(NewConfig(null, "site.name", "新值")));
        Assert.That(repository.InsertCount, Is.Zero);
    }

    /// <summary>更新参数键名时删除旧 key 并设置新 key。</summary>
    [Test]
    public async Task UpdateAsync_InvalidatesOldCacheKeyAndWritesNewKey()
    {
        var repository = new FakeRepository();
        repository.Configs.Add(NewConfig(1, "old.key", "旧值"));
        var cache = new FakeCache();
        cache.Values["old.key"] = "旧值";
        var service = CreateService(repository, cache);

        var updated = await service.UpdateAsync(NewConfig(1, "new.key", "新值"));

        Assert.That(updated, Is.True);
        Assert.That(cache.Values.ContainsKey("old.key"), Is.False);
        Assert.That(cache.Values["new.key"], Is.EqualTo("新值"));
        Assert.That(repository.Configs.Single().ConfigKey, Is.EqualTo("new.key"));
    }

    /// <summary>删除批次包含内置 Y 参数时整批拒绝，不产生部分删除。</summary>
    [Test]
    public void DeleteAsync_RejectsBatchContainingBuiltInParameter()
    {
        var repository = new FakeRepository();
        repository.Configs.Add(NewConfig(1, "normal.key", "普通值"));
        var builtIn = NewConfig(2, "system.secret", "内置值");
        builtIn.ConfigType = "Y";
        repository.Configs.Add(builtIn);
        var service = CreateService(repository, new FakeCache());

        Assert.ThrowsAsync<SysConfigBuiltInException>(async () =>
            await service.DeleteAsync([1, 2]));

        Assert.That(repository.DeleteCount, Is.Zero);
        Assert.That(repository.Configs, Has.Count.EqualTo(2));
    }

    /// <summary>分页参数被裁剪到服务端约束，避免超大单页请求。</summary>
    [Test]
    public async Task QueryAsync_ClampsPageAndPageSize()
    {
        var repository = new FakeRepository();
        var service = CreateService(repository, new FakeCache());

        await service.QueryAsync(new SysConfigQuery(), 0, 10000);

        Assert.That(repository.LastPageNum, Is.EqualTo(1));
        Assert.That(repository.LastPageSize, Is.EqualTo(200));
    }

    private static SysConfigService CreateService(FakeRepository repository, FakeCache cache) =>
        new(repository, cache, NullLogger<SysConfigService>.Instance);

    private static SysConfig NewConfig(long? id, string key, string value) => new()
    {
        ConfigId = id,
        ConfigName = key,
        ConfigKey = key,
        ConfigValue = value,
        ConfigType = "N"
    };

    private sealed class FakeRepository : ISysConfigRepository
    {
        public List<SysConfig> Configs { get; } = [];
        public int InsertCount { get; private set; }
        public int DeleteCount { get; private set; }
        public int LastPageNum { get; private set; }
        public int LastPageSize { get; private set; }

        public Task<SysConfigPage> QueryAsync(SysConfigQuery query, int pageNum, int pageSize,
            CancellationToken cancellationToken = default)
        {
            LastPageNum = pageNum;
            LastPageSize = pageSize;
            return Task.FromResult(new SysConfigPage([], 0));
        }

        public Task<SysConfig?> FindByIdAsync(long configId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Configs.FirstOrDefault(x => x.ConfigId == configId));

        public Task<SysConfig?> FindByKeyAsync(string configKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Configs.FirstOrDefault(x => x.ConfigKey == configKey));

        public Task<bool> ExistsKeyAsync(string configKey, long? exceptConfigId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Configs.Any(x => x.ConfigKey == configKey && x.ConfigId != exceptConfigId));

        public Task<long> InsertAsync(SysConfig config, CancellationToken cancellationToken = default)
        {
            InsertCount++;
            config.ConfigId = 100;
            Configs.Add(config);
            return Task.FromResult(100L);
        }

        public Task<bool> UpdateAsync(SysConfig config, CancellationToken cancellationToken = default)
        {
            var existing = Configs.FirstOrDefault(x => x.ConfigId == config.ConfigId);
            if (existing is null) return Task.FromResult(false);
            existing.ConfigName = config.ConfigName;
            existing.ConfigKey = config.ConfigKey;
            existing.ConfigValue = config.ConfigValue;
            existing.ConfigType = config.ConfigType;
            return Task.FromResult(true);
        }

        public Task<int> DeleteAsync(IReadOnlyList<long> configIds, CancellationToken cancellationToken = default)
        {
            var removed = Configs.RemoveAll(x => x.ConfigId.HasValue && configIds.Contains(x.ConfigId.Value));
            DeleteCount += removed;
            return Task.FromResult(removed);
        }

        public Task<IReadOnlyList<string>> GetAllKeysAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Configs.Select(x => x.ConfigKey).ToArray());
    }

    private sealed class FakeCache : ISysConfigCache
    {
        public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

        public Task<string?> GetAsync(string configKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Values.TryGetValue(configKey, out var value) ? value : null);

        public Task SetAsync(string configKey, string value, CancellationToken cancellationToken = default)
        {
            Values[configKey] = value;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string configKey, CancellationToken cancellationToken = default)
        {
            Values.Remove(configKey);
            return Task.CompletedTask;
        }

        public Task RemoveManyAsync(IReadOnlyList<string> configKeys, CancellationToken cancellationToken = default)
        {
            foreach (var key in configKeys) Values.Remove(key);
            return Task.CompletedTask;
        }
    }
}
