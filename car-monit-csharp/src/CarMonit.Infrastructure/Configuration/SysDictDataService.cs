/*
 * @description 实现 Java SysDictDataServiceImpl 的查询缓存和写后失效流程。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>从 MySQL 读取字典数据，使用 Redis 缓存活跃字典并发布版本变化。</summary>
/// <param name="repository">后台 MySQL 字典仓储。</param>
/// <param name="cache">Java sys_dict:{type} Redis 缓存适配器。</param>
public sealed class SysDictDataService(
    ISysDictDataRepository repository,
    ISysDictDataCache cache) : ISysDictDataService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<SysDictData>> QueryAsync(
        SysDictDataQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<SysDictData> Rows, long Total)> QueryPageAsync(
        SysDictDataQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        await repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken)
            .ConfigureAwait(false);

    /// <inheritdoc/>
    public Task<SysDictData?> FindByIdAsync(long dictCode, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(dictCode, cancellationToken);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>> FindByTypeAsync(
        string dictType, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dictType);
        var cached = await cache.GetAsync(dictType, cancellationToken).ConfigureAwait(false);
        if (cached is { Count: > 0 }) return cached;

        var rows = await repository.FindActiveByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        if (rows.Count > 0)
        {
            await TrySetAsync(dictType, rows, cancellationToken).ConfigureAwait(false);
            return rows;
        }
        return [];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>> FindByTypesAsync(
        string dictTypes, CancellationToken cancellationToken = default)
    {
        // Java 的 typemore 缓存复合输入串；保留同一缓存键，但规范化尾随分隔符后再查询 DB。
        if (string.IsNullOrWhiteSpace(dictTypes)) return [];
        var cacheKey = dictTypes;
        var cached = await cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
        if (cached is { Count: > 0 }) return cached;

        var types = cacheKey.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => value.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
        if (types.Length == 0) return [];

        var rows = await repository.FindActiveByTypesAsync(types, cancellationToken).ConfigureAwait(false);
        if (rows.Count > 0) await TrySetAsync(cacheKey, rows, cancellationToken).ConfigureAwait(false);
        return rows;
    }

    /// <inheritdoc/>
    public Task<string?> FindLabelAsync(
        string dictType, string dictValue, CancellationToken cancellationToken = default) =>
        repository.FindLabelAsync(dictType, dictValue, cancellationToken);

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysDictData item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        Validate(item);
        var id = await repository.InsertAsync(item, cancellationToken).ConfigureAwait(false);
        await InvalidateAsync(item.DictType, cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysDictData item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        Validate(item);
        if (!item.DictCode.HasValue) throw new ArgumentException("修改字典项必须提供 dictCode。", nameof(item));
        var existing = await repository.FindByIdAsync(item.DictCode.Value, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"字典项 {item.DictCode} 不存在。");
        var oldType = existing.DictType;
        var updated = await repository.UpdateAsync(item, cancellationToken).ConfigureAwait(false);
        if (updated)
        {
            await InvalidateAsync(oldType, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(oldType, item.DictType, StringComparison.Ordinal))
                await InvalidateAsync(item.DictType, cancellationToken).ConfigureAwait(false);
        }
        return updated;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> dictCodes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dictCodes);
        var ids = dictCodes.Distinct().ToArray();
        if (ids.Length == 0) return 0;
        var previousTypes = await repository.GetAllTypesAsync(cancellationToken).ConfigureAwait(false);
        var count = await repository.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
        if (count > 0)
        {
            var currentTypes = await repository.GetAllTypesAsync(cancellationToken).ConfigureAwait(false);
            await cache.RemoveManyAsync(previousTypes.Concat(currentTypes).Distinct(StringComparer.Ordinal).ToArray(),
                cancellationToken).ConfigureAwait(false);
        }
        return count;
    }

    private static void Validate(SysDictData item)
    {
        if (string.IsNullOrWhiteSpace(item.DictLabel) || item.DictLabel.Length > 100)
            throw new ArgumentException("字典标签不能为空且不能超过100个字符。", nameof(item));
        if (string.IsNullOrWhiteSpace(item.DictValue) || item.DictValue.Length > 100)
            throw new ArgumentException("字典键值不能为空且不能超过100个字符。", nameof(item));
        if (string.IsNullOrWhiteSpace(item.DictType) || item.DictType.Length > 100)
            throw new ArgumentException("字典类型不能为空且不能超过100个字符。", nameof(item));
    }

    private async Task InvalidateAsync(string? affectedType, CancellationToken cancellationToken)
    {
        var types = await repository.GetAllTypesAsync(cancellationToken).ConfigureAwait(false);
        var keys = affectedType is null
            ? types
            : types.Append(affectedType).Distinct(StringComparer.Ordinal).ToArray();
        await cache.RemoveManyAsync(keys, cancellationToken).ConfigureAwait(false);
    }

    private async Task TrySetAsync(
        string key, IReadOnlyList<SysDictData> rows, CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetAsync(key, rows, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Redis 字典缓存不是事实数据；序列化/连接失败时允许此次请求直接返回数据库结果。
        }
    }
}
