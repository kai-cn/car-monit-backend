/*
 * @description 兼容 Java DictUtils 的 sys_dict:{dictType} JSON 列表缓存。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies StackExchange.Redis
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Entities;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>读取和写入旧系统字典缓存键，使用 JSON 保留中文标签和字段名。</summary>
/// <param name="multiplexer">共享 Redis 连接。</param>
/// <param name="options">Redis 逻辑库选项。</param>
public sealed class RuoYiRedisSysDictDataCache(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : ISysDictDataCache
{
    private const string Prefix = "sys_dict:";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SysDictData>?> GetAsync(
        string key, CancellationToken cancellationToken = default)
    {
        Validate(key);
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync(Prefix + key).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNull) return null;
        try
        {
            return JsonSerializer.Deserialize<List<SysDictData>>(value.ToString(), JsonOptions);
        }
        catch (JsonException)
        {
            // Java 与 C# 的版本差异或历史脏值只导致回源，不能阻断字典查询。
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task SetAsync(
        string key, IReadOnlyList<SysDictData> values, CancellationToken cancellationToken = default)
    {
        Validate(key);
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();
        var serialized = JsonSerializer.Serialize(values, JsonOptions);
        if (System.Text.Encoding.UTF8.GetByteCount(serialized) > options.Value.MaxSerializedValueBytes)
        {
            // 字典列表是缓存不是事实数据；超过共享缓存单 key 上限时不写入 Redis。
            return;
        }
        await _database.StringSetAsync(Prefix + key, serialized).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveManyAsync(
        IReadOnlyList<string> keys, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0) return;
        foreach (var key in keys) Validate(key);
        cancellationToken.ThrowIfCancellationRequested();
        var redisKeys = keys.Distinct(StringComparer.Ordinal)
            .Select(key => (RedisKey)(Prefix + key)).ToArray();
        await _database.KeyDeleteAsync(redisKeys).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void Validate(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 200 ||
            key.Contains('*') || key.Contains('\r') || key.Contains('\n'))
            throw new ArgumentException("字典缓存 key 无效。", nameof(key));
    }
}
