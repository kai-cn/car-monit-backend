/*
 * @description 通过 StackExchange.Redis INFO/DBSIZE 采集 Redis 缓存监控数据。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.Redis;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.Monitoring;

/// <summary>读取部署配置中 Redis 逻辑库所在的第一个可用节点。</summary>
/// <param name="multiplexer">由 DI 管理的共享 Redis 连接。</param>
/// <param name="options">Redis 逻辑数据库配置。</param>
public sealed class RedisCacheMonitorService(
    IConnectionMultiplexer multiplexer,
    IOptions<RedisSharingOptions> options) : IRedisCacheMonitorService
{
    /// <inheritdoc/>
    public Task<RedisCacheMonitorSnapshot> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var endpoints = multiplexer.GetEndPoints();
        if (endpoints.Length == 0)
            throw new InvalidOperationException("Redis 未提供可监控的服务端节点。");

        var server = multiplexer.GetServer(endpoints[0]);
        if (!server.IsConnected)
            throw new InvalidOperationException("Redis 监控节点当前不可连接。");

        var infoGroups = server.Info();
        var info = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in infoGroups)
        {
            foreach (var item in group)
                info[$"{group.Key}:{item.Key}"] = item.Value;
        }

        var commandStats = RedisCacheMonitorParser.ParseCommandStats(
            server.Info("commandstats").SelectMany(group => group));
        var databaseSize = server.DatabaseSize(options.Value.Database);
        return Task.FromResult(new RedisCacheMonitorSnapshot
        {
            Info = info,
            DbSize = databaseSize,
            CommandStats = commandStats
        });
    }
}

/// <summary>解析 Redis INFO commandstats 字段，避免把原始命令参数暴露给 UI。</summary>
public static class RedisCacheMonitorParser
{
    /// <summary>仅输出命令名与 calls 计数。</summary>
    /// <param name="values">Redis INFO commandstats 字段集合。</param>
    /// <returns>按命令名排序的调用数列表。</returns>
    public static IReadOnlyList<RedisCommandStat> ParseCommandStats(
        IEnumerable<KeyValuePair<string, string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var result = new List<RedisCommandStat>();
        foreach (var item in values)
        {
            if (!item.Key.StartsWith("cmdstat_", StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(item.Value))
                continue;

            var calls = item.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault(part => part.StartsWith("calls=", StringComparison.Ordinal));
            if (calls is null || !long.TryParse(calls.AsSpan("calls=".Length), out var count))
                continue;

            result.Add(new RedisCommandStat
            {
                Name = item.Key["cmdstat_".Length..],
                Value = count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            });
        }
        return result.OrderBy(item => item.Name, StringComparer.Ordinal).ToArray();
    }
}
