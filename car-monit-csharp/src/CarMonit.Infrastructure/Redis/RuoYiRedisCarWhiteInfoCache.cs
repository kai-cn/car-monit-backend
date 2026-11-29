using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>与 Java RedisCache 共享固定 white_car_list 字符串键的 JSON 快照适配器。</summary>
/// <param name="multiplexer">与 Java backend/API 共享的 Redis 连接。</param>
/// <remarks>Redis key 不带 cm: 前缀且没有 TTL，保持 Constants.white_car_list 原名；JSON 数组元素保留 Java 类名 @type。</remarks>
public sealed class RuoYiRedisCarWhiteInfoCache(IConnectionMultiplexer multiplexer) : ICarWhiteInfoCache
{
    private const string Key = "white_car_list";
    private const string JavaType = "com.ruoyi.manager.domain.CarWhiteInfo";
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly IDatabase _database = multiplexer.GetDatabase();

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWhiteInfo>?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync(Key).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty) return null;
        var root = JsonNode.Parse(value.ToString());
        if (root is not JsonArray array) return null;
        var items = new List<CarWhiteInfo>(array.Count);
        foreach (var entry in array)
        {
            if (entry is not JsonObject item) continue;
            item.Remove("@type");
            var whiteInfo = item.Deserialize<CarWhiteInfo>(Options);
            if (whiteInfo is not null) items.Add(whiteInfo);
        }
        return items;
    }

    /// <inheritdoc/>
    public async Task SetAsync(IReadOnlyList<CarWhiteInfo> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();
        var array = new JsonArray();
        foreach (var item in items)
        {
            var node = JsonSerializer.SerializeToNode(item, Options) as JsonObject
                ?? throw new JsonException("无法序列化白名单档案。");
            node["@type"] = JavaType;
            array.Add(node);
        }
        await _database.StringSetAsync(Key, array.ToJsonString(Options))
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
