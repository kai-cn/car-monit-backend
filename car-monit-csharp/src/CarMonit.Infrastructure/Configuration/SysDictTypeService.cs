/*
 * @description 实现 Java SysDictTypeServiceImpl 的类型唯一、引用保护和事务改名服务。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>字典类型管理服务；类型改名与子表数据迁移由仓储事务保证原子性。</summary>
/// <param name="repository">后台 MySQL 字典类型仓储。</param>
/// <param name="dictCache">Java sys_dict:{type} 字典列表缓存。</param>
/// <param name="versions">BigScreen 读取的共享字典版本。</param>
/// <param name="logger">Redis 缓存失效失败日志。</param>
public sealed class SysDictTypeService(
    ISysDictTypeRepository repository,
    ISysDictDataCache dictCache,
    IDictVersionService versions,
    ILogger<SysDictTypeService> logger) : ISysDictTypeService
{
    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysDictType> Rows, long Total)> QueryAsync(
        SysDictTypeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return await repository.QueryAsync(query, Math.Max(1, pageNum),
            Math.Clamp(pageSize, 1, 200), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysDictType>> FindAllAsync(CancellationToken cancellationToken = default) =>
        repository.FindAllAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<SysDictType?> FindByIdAsync(long dictId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(dictId, cancellationToken);

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysDictType item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        Validate(item);
        if (await repository.ExistsTypeAsync(item.DictType, cancellationToken: cancellationToken).ConfigureAwait(false))
            throw new SysDictTypeConflictException($"新增字典'{item.DictName}'失败，字典类型已存在");

        var id = await repository.InsertAsync(item, cancellationToken).ConfigureAwait(false);
        await BumpVersionsAsync("sysdict", cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysDictType item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        Validate(item);
        if (!item.DictId.HasValue) throw new ArgumentException("修改字典类型必须提供 dictId。", nameof(item));

        var existing = await repository.FindByIdAsync(item.DictId.Value, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"字典类型 {item.DictId} 不存在。");
        var oldType = existing.DictType;
        if (await repository.ExistsTypeAsync(item.DictType, item.DictId, cancellationToken).ConfigureAwait(false))
            throw new SysDictTypeConflictException($"修改字典'{item.DictName}'失败，字典类型已存在");

        var changed = await repository.UpdateAndRenameDataAsync(item, oldType, cancellationToken)
            .ConfigureAwait(false);
        if (!changed) return false;

        var knownTypes = await repository.FindAllAsync(cancellationToken).ConfigureAwait(false);
        var keys = knownTypes.Select(type => type.DictType)
            .Append(oldType).Append(item.DictType)
            .Distinct(StringComparer.Ordinal).ToArray();
        await TryRemoveCacheAsync(keys, cancellationToken).ConfigureAwait(false);

        await BumpVersionsAsync("sysdict", cancellationToken).ConfigureAwait(false);
        if (oldType == "plate_color" || item.DictType == "plate_color")
            await BumpVersionsAsync("plate_color", cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<long> dictIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dictIds);
        var ids = dictIds.Where(id => id > 0).Distinct().ToArray();
        if (ids.Length == 0) return 0;

        var before = await repository.FindAllAsync(cancellationToken).ConfigureAwait(false);
        var deleted = await repository.DeleteIfUnusedAsync(ids, cancellationToken).ConfigureAwait(false);
        if (deleted == 0) return 0;

        var after = await repository.FindAllAsync(cancellationToken).ConfigureAwait(false);
        var keys = before.Select(type => type.DictType)
            .Concat(after.Select(type => type.DictType))
            .Distinct(StringComparer.Ordinal).ToArray();
        await TryRemoveCacheAsync(keys, cancellationToken).ConfigureAwait(false);

        await BumpVersionsAsync("sysdict", cancellationToken).ConfigureAwait(false);
        if (before.Any(type => type.DictId.HasValue && ids.Contains(type.DictId.Value) && type.DictType == "plate_color"))
            await BumpVersionsAsync("plate_color", cancellationToken).ConfigureAwait(false);
        return deleted;
    }

    /// <inheritdoc/>
    public async Task ClearCacheAsync(CancellationToken cancellationToken = default)
    {
        var types = await repository.FindAllAsync(cancellationToken).ConfigureAwait(false);
        await TryRemoveCacheAsync(types.Select(type => type.DictType).ToArray(), cancellationToken)
            .ConfigureAwait(false);
        await BumpVersionsAsync("sysdict", cancellationToken).ConfigureAwait(false);
    }

    private static void Validate(SysDictType item)
    {
        if (string.IsNullOrWhiteSpace(item.DictName) || item.DictName.Length > 100)
            throw new ArgumentException("字典名称不能为空且不能超过100个字符。", nameof(item));
        if (string.IsNullOrWhiteSpace(item.DictType) || item.DictType.Length > 100)
            throw new ArgumentException("字典类型不能为空且不能超过100个字符。", nameof(item));
        if (item.Status is not ("0" or "1"))
            throw new ArgumentException("字典状态只允许 0 或 1。", nameof(item));
    }

    private async Task TryRemoveCacheAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0) return;
        try
        {
            await dictCache.RemoveManyAsync(keys, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "删除字典类型 Redis 缓存失败，Count={Count}", keys.Count);
        }
    }

    private async Task BumpVersionsAsync(string domain, CancellationToken cancellationToken)
    {
        try
        {
            await versions.BumpAsync(domain, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "递增字典版本失败，Domain={Domain}", domain);
        }
    }
}

/// <summary>字典类型编码已存在冲突。</summary>
/// <param name="message">可展示给管理端的冲突说明。</param>
public sealed class SysDictTypeConflictException(string message) : Exception(message);
