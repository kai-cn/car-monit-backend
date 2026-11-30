/*
 * @description 定义 Java CacheController 的 Redis INFO、DBSIZE 和命令统计响应结构。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>Redis 缓存监控快照。</summary>
public sealed class RedisCacheMonitorSnapshot
{
    /// <summary>Redis INFO 的唯一键值快照。</summary>
    public IReadOnlyDictionary<string, string> Info { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
    /// <summary>当前逻辑数据库键数。</summary>
    public long DbSize { get; init; }
    /// <summary>Redis commandstats 饼图数据。</summary>
    public IReadOnlyList<RedisCommandStat> CommandStats { get; init; } = Array.Empty<RedisCommandStat>();
}

/// <summary>单条 Redis 命令调用次数。</summary>
public sealed class RedisCommandStat
{
    /// <summary>命令名，例如 get、set、eval。</summary>
    public string Name { get; init; } = "";
    /// <summary>Redis INFO commandstats 中 calls 的十进制计数。</summary>
    public string Value { get; init; } = "0";
}
