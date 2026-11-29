using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Warnings;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>使用 Java 固定 car_warning_list 键缓存最新 100 条预警。</summary>
/// <param name="multiplexer">与 Java backend/API 共享的 Redis 连接。</param>
/// <param name="logger">缓存解析失败日志。</param>
/// <remarks>保留 raw key 名称和 600 秒 TTL；不把该键改写到通用 cm: 命名空间。</remarks>
public sealed class RuoYiRedisCarWarningInfoCache(
    IConnectionMultiplexer multiplexer,
    ILogger<RuoYiRedisCarWarningInfoCache> logger) : ICarWarningInfoCache
{
    private const string Key = "car_warning_list";
    private const string JavaType = "com.ruoyi.manager.domain.CarWarningInfo";
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(600);
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly IDatabase _database = multiplexer.GetDatabase();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync(Key).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty) return null;
        try
        {
            var root = JsonNode.Parse(value.ToString());
            var array = root as JsonArray;
            if (array is null && root is JsonObject wrapper &&
                wrapper.TryGetPropertyValue("values", out var valuesNode))
                array = valuesNode as JsonArray;
            if (array is null) return null;

            var rows = new List<CarWarningInfo>(array.Count);
            foreach (var node in array)
            {
                if (node is not JsonObject item) continue;
                item.Remove("@type");
                var row = item.Deserialize<CarWarningInfo>(Options);
                if (row is not null) rows.Add(row);
            }
            return rows;
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "car_warning_list Redis JSON 无法解析，回源 MySQL。");
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();
        var array = new JsonArray();
        foreach (var item in items.Take(100))
        {
            var node = JsonSerializer.SerializeToNode(item, Options) as JsonObject
                ?? throw new JsonException("无法序列化预警记录。");
            node["@type"] = JavaType;
            array.Add(node);
        }
        await _database.StringSetAsync(Key, array.ToJsonString(Options), Ttl)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
