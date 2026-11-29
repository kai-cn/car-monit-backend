/*
 * @description 原子刷新 Java car_list_jc/car_list/car_list_version 三个共享 Redis 键。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies StackExchange.Redis、System.Text.Json
 */
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Redis;

/// <summary>复现 Java CarInfoServiceImpl.updateRedisCarList 的共享 key 和无 TTL 协议。</summary>
/// <param name="carInfoService">车辆档案管理查询端口。</param>
/// <param name="multiplexer">与 Java backend/API 共用的 Redis 连接。</param>
/// <param name="logger">缓存刷新诊断日志。</param>
public sealed class RuoYiRedisCarInfoSnapshotRefresher(
    ICarInfoService carInfoService,
    IConnectionMultiplexer multiplexer,
    ILogger<RuoYiRedisCarInfoSnapshotRefresher> logger) : ICarInfoRedisSnapshotRefresher
{
    private const string CarListKey = "car_list";
    private const string CarListJcKey = "car_list_jc";
    private const string CarListVersionKey = "car_list_version";
    private const string CarInfoJavaType = "com.ruoyi.manager.domain.CarInfo";
    private const string CarVoJavaType = "com.ruoyi.base.domain.CarVO";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <inheritdoc/>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var rows = await carInfoService.QueryAsync(new CarInfo(), cancellationToken).ConfigureAwait(false);

        var complete = new JsonArray();
        var ids = new JsonArray();
        foreach (var item in rows)
        {
            var car = JsonSerializer.SerializeToNode(item, Options) as JsonObject
                ?? throw new JsonException("无法序列化车辆档案共享快照。");
            car["@type"] = CarInfoJavaType;
            complete.Add(car);

            var compact = new JsonObject
            {
                ["@type"] = CarVoJavaType,
                ["carId"] = item.Id,
                ["carNo"] = item.CarNo,
                ["trackId"] = item.TrackId,
                ["trackJosn"] = item.TrackJosn,
                ["flag"] = item.Flag
            };
            ids.Add(compact);
        }

        var version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        var database = multiplexer.GetDatabase();
        // MSET writes all three legacy keys in one atomic Redis command and keeps their no-expiry policy.
        var committed = await database.StringSetAsync(
            [
                new KeyValuePair<RedisKey, RedisValue>(CarListJcKey, ids.ToJsonString(Options)),
                new KeyValuePair<RedisKey, RedisValue>(CarListKey, complete.ToJsonString(Options)),
                new KeyValuePair<RedisKey, RedisValue>(CarListVersionKey, JsonSerializer.Serialize(version, Options))
            ]).WaitAsync(cancellationToken).ConfigureAwait(false);

        if (!committed)
        {
            throw new InvalidOperationException("Redis MSET 未提交车辆共享缓存快照。");
        }
        logger.LogInformation("已刷新 Java/API 共用车辆档案缓存；RecordCount={RecordCount} Version={Version}",
            rows.Count, version);
    }
}

/// <summary>Redis 未启用的本地/测试替代实现；明确报告未执行缓存刷新。</summary>
public sealed class DisabledCarInfoRedisSnapshotRefresher(
    ILogger<DisabledCarInfoRedisSnapshotRefresher> logger) : ICarInfoRedisSnapshotRefresher
{
    /// <inheritdoc/>
    public Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning("RedisSharing 未启用，人工核实后的 car_list 快照没有刷新；生产环境必须启用 Redis。");
        return Task.CompletedTask;
    }
}
