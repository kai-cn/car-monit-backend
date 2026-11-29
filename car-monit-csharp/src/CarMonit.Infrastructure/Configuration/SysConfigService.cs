/*
 * @description 实现 Java SysConfigServiceImpl 的唯一性、内置参数保护和缓存同步。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>参数配置业务服务；MySQL 保存事实数据，Redis 仅缓存配置键值。</summary>
/// <param name="repository">后台 MySQL sys_config 仓储。</param>
/// <param name="cache">Java sys_config:{key} 兼容缓存。</param>
/// <param name="logger">缓存失效与回源异常日志。</param>
public sealed class SysConfigService(
    ISysConfigRepository repository,
    ISysConfigCache cache,
    ILogger<SysConfigService> logger) : ISysConfigService
{
    /// <inheritdoc/>
    public Task<SysConfigPage> QueryAsync(
        SysConfigQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var safePage = Math.Max(1, pageNum);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        return repository.QueryAsync(query, safePage, safeSize, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<SysConfig?> FindByIdAsync(long configId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(configId, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> GetValueByKeyAsync(string configKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configKey);
        var cached = await cache.GetAsync(configKey, cancellationToken).ConfigureAwait(false);
        if (cached is not null) return cached;

        var config = await repository.FindByKeyAsync(configKey, cancellationToken).ConfigureAwait(false);
        if (config is null) return "";
        await TrySetCacheAsync(config.ConfigKey, config.ConfigValue, cancellationToken).ConfigureAwait(false);
        return config.ConfigValue;
    }

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        Validate(config);
        if (await repository.ExistsKeyAsync(config.ConfigKey, cancellationToken: cancellationToken).ConfigureAwait(false))
            throw new SysConfigConflictException($"新增参数“{config.ConfigName}”失败，参数键名已存在。");

        var id = await repository.InsertAsync(config, cancellationToken).ConfigureAwait(false);
        await TrySetCacheAsync(config.ConfigKey, config.ConfigValue, cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        Validate(config);
        if (!config.ConfigId.HasValue) throw new ArgumentException("修改参数必须提供 configId。", nameof(config));

        var existing = await repository.FindByIdAsync(config.ConfigId.Value, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"参数配置 {config.ConfigId} 不存在。");
        var oldKey = existing.ConfigKey;
        if (await repository.ExistsKeyAsync(config.ConfigKey, config.ConfigId, cancellationToken).ConfigureAwait(false))
            throw new SysConfigConflictException($"修改参数“{config.ConfigName}”失败，参数键名已存在。");

        var updated = await repository.UpdateAsync(config, cancellationToken).ConfigureAwait(false);
        if (updated)
        {
            if (!string.Equals(oldKey, config.ConfigKey, StringComparison.Ordinal))
                await TryRemoveCacheAsync(oldKey, cancellationToken).ConfigureAwait(false);
            await TrySetCacheAsync(config.ConfigKey, config.ConfigValue, cancellationToken).ConfigureAwait(false);
        }
        return updated;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<long> configIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configIds);
        var ids = configIds.Distinct().ToArray();
        if (ids.Length == 0) return 0;

        var existing = new List<SysConfig>(ids.Length);
        foreach (var id in ids)
        {
            var config = await repository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
            if (config is not null) existing.Add(config);
        }

        var builtIn = existing.FirstOrDefault(config =>
            string.Equals(config.ConfigType, "Y", StringComparison.OrdinalIgnoreCase));
        if (builtIn is not null)
            throw new SysConfigBuiltInException($"内置参数【{builtIn.ConfigKey}】不能删除。");

        var count = await repository.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
        if (count > 0)
        {
            // Java 删除一个或多个参数时清空整个 sys_config namespace；这里只删除已知 DB 键。
            var keys = await repository.GetAllKeysAsync(cancellationToken).ConfigureAwait(false);
            var invalidationKeys = keys.Concat(existing.Select(config => config.ConfigKey))
                .Distinct(StringComparer.Ordinal).ToArray();
            await TryRemoveManyCacheAsync(invalidationKeys, cancellationToken).ConfigureAwait(false);
        }
        return count;
    }

    /// <inheritdoc/>
    public async Task ClearCacheAsync(CancellationToken cancellationToken = default)
    {
        var keys = await repository.GetAllKeysAsync(cancellationToken).ConfigureAwait(false);
        await TryRemoveManyCacheAsync(keys, cancellationToken).ConfigureAwait(false);
    }

    private static void Validate(SysConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.ConfigName) || config.ConfigName.Length > 100)
            throw new ArgumentException("参数名称不能为空且不能超过100个字符。", nameof(config));
        if (string.IsNullOrWhiteSpace(config.ConfigKey) || config.ConfigKey.Length > 100)
            throw new ArgumentException("参数键名不能为空且不能超过100个字符。", nameof(config));
        if (config.ConfigValue is null || config.ConfigValue.Length > 500)
            throw new ArgumentException("参数键值不能为空且不能超过500个字符。", nameof(config));
        if (config.ConfigType is not ("Y" or "N"))
            throw new ArgumentException("参数内置标志只允许 Y 或 N。", nameof(config));
    }

    private async Task TrySetCacheAsync(string key, string value, CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetAsync(key, value, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // 缓存故障不能回滚已经提交的 MySQL 事实数据；后续读请求回源并重建缓存。
            logger.LogWarning(exception, "写入 sys_config 缓存失败，Key={ConfigKey}", key);
        }
    }

    private async Task TryRemoveCacheAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await cache.RemoveAsync(key, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "删除 sys_config 缓存失败，Key={ConfigKey}", key);
        }
    }

    private async Task TryRemoveManyCacheAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        try
        {
            await cache.RemoveManyAsync(keys, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "批量删除 sys_config 缓存失败，Count={Count}", keys.Count);
        }
    }
}

/// <summary>表示参数键名与其他配置冲突。</summary>
/// <param name="message">可以展示的业务冲突说明。</param>
public sealed class SysConfigConflictException(string message) : Exception(message);

/// <summary>表示批量删除包含系统内置参数。</summary>
/// <param name="message">可以展示的内置保护说明。</param>
public sealed class SysConfigBuiltInException(string message) : Exception(message);
