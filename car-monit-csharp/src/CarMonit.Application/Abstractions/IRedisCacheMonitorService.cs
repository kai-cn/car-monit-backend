/*
 * @description 定义与 Java CacheController 对齐的 Redis INFO、DBSIZE 和命令统计读取服务。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>读取当前 Redis 节点的运行信息和命令调用统计。</summary>
public interface IRedisCacheMonitorService
{
    /// <summary>采集 Redis INFO、当前逻辑库键数和命令调用数。</summary>
    /// <param name="cancellationToken">监控请求的取消信号。</param>
    /// <returns>Redis 节点信息、数据库键数及 commandstats 饼图数据。</returns>
    /// <exception cref="InvalidOperationException">Redis 未启用、没有可用节点或监控命令不可用时抛出。</exception>
    Task<RedisCacheMonitorSnapshot> GetInfoAsync(CancellationToken cancellationToken = default);
}
