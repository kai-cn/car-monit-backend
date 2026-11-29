using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Warnings;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>维护 Java car_warning_list、car_warning_rule:* 和车辆历史轨迹 Redis 读取协议。</summary>
/// <param name="multiplexer">与 Java backend/API 共用的 Redis 多路复用连接。</param>
/// <remarks>所有键保持 Constants 原始命名；不增加通用 cm: 前缀，预警列表 TTL 固定为 600 秒。</remarks>
public sealed class RuoYiRedisCarWarningInfoCache(IConnectionMultiplexer multiplexer) : ICarWarningInfoCache
{
    private const string WarningListKey = "car_warning_list";
    private const string WarningRangeKeyPrefix = "car_warning_rule:";
    private const string JavaType = "com.ruoyi.manager.domain.CarWarningInfo";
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
        var value = await _database.StringGetAsync(WarningListKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty) return null;
        var root = JsonNode.Parse(value.ToString());
        if (root is not JsonArray array) return null;

        var rows = new List<CarWarningInfo>(array.Count);
        foreach (var node in array)
        {
            if (node is not JsonObject item) continue;
            item.Remove("@type");
            var parsed = item.Deserialize<CarWarningInfo>(Options);
            if (parsed is not null) rows.Add(parsed);
        }
        return rows;
    }

    /// <inheritdoc/>
    public async Task SetAsync(IReadOnlyList<CarWarningInfo> items, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        cancellationToken.ThrowIfCancellationRequested();
        var array = new JsonArray();
        foreach (var item in items)
        {
            var node = JsonSerializer.SerializeToNode(item, Options) as JsonObject
                ?? throw new JsonException("无法序列化预警车辆记录。");
            node["@type"] = JavaType;
            array.Add(node);
        }
        await _database.StringSetAsync(WarningListKey, array.ToJsonString(Options), TimeSpan.FromSeconds(600))
            .WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetNoticeRangeIdsAsync(
        long userId, string noticeType, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = $"{WarningRangeKeyPrefix}{userId}type{noticeType}";
        var value = await _database.StringGetAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty) return [];

        var root = JsonNode.Parse(value.ToString());
        if (root is not JsonArray array) return [];
        return array.Select(node => node?.GetValue<string>())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<JsonElement?> GetTrailHistoryAsync(
        string carNo, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carNo);
        cancellationToken.ThrowIfCancellationRequested();
        var fullKey = $"car_history_trail:{carNo}";
        var value = await _database.StringGetAsync(fullKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNullOrEmpty)
        {
            var pageKey = $"car_history_trail_page:{carNo}";
            value = await _database.StringGetAsync(pageKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (value.IsNullOrEmpty) return null;
        using var document = JsonDocument.Parse(value.ToString());
        return document.RootElement.Clone();
    }
}
