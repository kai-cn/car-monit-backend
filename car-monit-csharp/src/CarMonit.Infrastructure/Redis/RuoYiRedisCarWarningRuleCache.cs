using System.Text.Json;
using System.Text.Encodings.Web;
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>更新并读取 Java CAR_WARNING_RULE Redis 键；使用 SCAN 迭代旧键，不执行 KEYS *。</summary>
/// <param name="multiplexer">Redis 多路复用连接。</param>
/// <param name="options">Redis 逻辑数据库索引。</param>
/// <param name="logger">缓存刷新日志。</param>
public sealed class RuoYiRedisCarWarningRuleCache(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options,
    ILogger<RuoYiRedisCarWarningRuleCache> logger) : ICarWarningRuleCache
{
    private const string KeyPattern = "car_warning_rule:*";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async Task ReplaceAsync(
        IReadOnlyDictionary<string, IReadOnlyList<string>> rules,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var expected = rules.Keys.ToHashSet(StringComparer.Ordinal);
        var stale = FindExistingKeys().Where(key => !expected.Contains(key)).ToArray();

        foreach (var (key, values) in rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!key.StartsWith("car_warning_rule:", StringComparison.Ordinal))
                throw new ArgumentException("预警规则缓存键必须使用 car_warning_rule: 前缀。", nameof(rules));
            var json = JsonSerializer.Serialize(values, JsonOptions);
            await _database.StringSetAsync(key, json).WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var batch in stale.Chunk(500))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _database.KeyDeleteAsync(batch.Select(key => (RedisKey)key).ToArray())
                .WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        logger.LogInformation(
            "预警规则 Redis 投影已刷新；ActiveKeys={ActiveKeys} RemovedKeys={RemovedKeys}",
            rules.Count, stale.Length);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetRangesAsync(
        long userId, string noticeType, CancellationToken cancellationToken = default)
    {
        if (userId <= 0) return [];
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeType);
        cancellationToken.ThrowIfCancellationRequested();
        var key = $"car_warning_rule:{userId}type{noticeType.Trim()}";
        var value = await _database.StringGetAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty) return [];
        try
        {
            return JsonSerializer.Deserialize<string[]>(value.ToString(), JsonOptions) ?? [];
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "预警规则 Redis 值格式异常；Key={CacheKey}", key);
            return [];
        }
    }

    private IEnumerable<string> FindExistingKeys()
    {
        var endpoints = multiplexer.GetEndPoints(configuredOnly: true);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in endpoints)
        {
            var server = multiplexer.GetServer(endpoint);
            if (!server.IsConnected || server.IsReplica) continue;
            foreach (var key in server.Keys(_database.Database, KeyPattern, pageSize: 500))
            {
                var text = key.ToString();
                if (seen.Add(text)) yield return text;
            }
        }
    }
}
