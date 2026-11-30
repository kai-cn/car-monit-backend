/*
 * @description 读取 Java CarInfoService 写入的无 TTL Redis car_list Fastjson JSON 快照。
 * @author GPT-6
 * @date 2026-11-30
 * @dependencies StackExchange.Redis、System.Text.Json
 */
using System.Text.Json;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>跨语言读取重点车辆 car_list；不会将这个大列表塞进 10KB 小缓存接口。</summary>
/// <param name="multiplexer">共享 Redis 多路复用连接。</param>
/// <param name="options">共享 Redis 逻辑库配置。</param>
public sealed class RuoYiRedisCarInfoSnapshotReader(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : ICarInfoSnapshotReader
{
    private const int MaxSnapshotBytes = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
        MaxDepth = 32
    };
    private readonly IDatabase _database = multiplexer.GetDatabase(options.Value.Database);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarInfo>?> GetCarListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync("car_list").WaitAsync(cancellationToken).ConfigureAwait(false);
        if (value.IsNull)
        {
            return null;
        }

        var json = value.ToString();
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxSnapshotBytes)
        {
            throw new InvalidOperationException("Redis car_list 快照超过 64 MiB 安全读取上限。");
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("@value", out var typedValue) &&
                typedValue.ValueKind == JsonValueKind.Array)
            {
                root = typedValue;
            }

            if (root.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Redis car_list 不是预期的 JSON 数组或 Fastjson @value 包装。");
            }

            var rows = new List<CarInfo>(root.GetArrayLength());
            foreach (var item in root.EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = item.Deserialize<CarInfo>(JsonOptions);
                if (row is not null)
                {
                    rows.Add(row);
                }
            }

            return rows;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Redis car_list 快照无法按 Java Fastjson CarInfo 协议解析。", exception);
        }
    }
}
