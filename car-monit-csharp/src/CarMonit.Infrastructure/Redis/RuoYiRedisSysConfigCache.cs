/*
 * @description 兼容 Java Constants.SYS_CONFIG_KEY 的参数配置 Redis 缓存。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies StackExchange.Redis
 */
using System.Text.Json;
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>使用原始 sys_config:{configKey} 键名与 Fastjson 字符串 JSON 编码。</summary>
/// <param name="multiplexer">共享 Redis 连接。</param>
/// <param name="options">Redis 逻辑库选项。</param>
public sealed class RuoYiRedisSysConfigCache(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : ISysConfigCache
{
    private const string KeyPrefix = "sys_config:";
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async Task<string?> GetAsync(string configKey, CancellationToken cancellationToken = default)
    {
        ValidateKey(configKey);
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync(KeyPrefix + configKey)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNull) return null;

        var raw = value.ToString();
        try { return JsonSerializer.Deserialize<string>(raw) ?? raw; }
        catch (JsonException) { return raw; }
    }

    /// <inheritdoc/>
    public async Task SetAsync(string configKey, string value, CancellationToken cancellationToken = default)
    {
        ValidateKey(configKey);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();
        var serialized = JsonSerializer.Serialize(value);
        await _database.StringSetAsync(KeyPrefix + configKey, serialized)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string configKey, CancellationToken cancellationToken = default)
    {
        ValidateKey(configKey);
        cancellationToken.ThrowIfCancellationRequested();
        await _database.KeyDeleteAsync(KeyPrefix + configKey)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveManyAsync(IReadOnlyList<string> configKeys, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configKeys);
        if (configKeys.Count == 0) return;
        foreach (var key in configKeys) ValidateKey(key);
        cancellationToken.ThrowIfCancellationRequested();
        var redisKeys = configKeys.Distinct(StringComparer.Ordinal)
            .Select(key => (RedisKey)(KeyPrefix + key)).ToArray();
        await _database.KeyDeleteAsync(redisKeys).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateKey(string configKey)
    {
        if (string.IsNullOrWhiteSpace(configKey) || configKey.Length > 100 ||
            configKey.Contains('*', StringComparison.Ordinal) ||
            configKey.Contains('\r', StringComparison.Ordinal) ||
            configKey.Contains('\n', StringComparison.Ordinal))
        {
            throw new ArgumentException("参数配置键名无效。", nameof(configKey));
        }
    }
}
