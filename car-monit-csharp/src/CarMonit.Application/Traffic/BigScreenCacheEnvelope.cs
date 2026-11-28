/*
 * @description 描述大屏统计/实时预警缓存的有效期和 stale 回退截止时间。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Application.Traffic;

/// <summary>用于 L1/L2 两级缓存的轻量缓存封装。</summary>
/// <typeparam name="T">缓存数据类型。</typeparam>
/// <param name="Value">缓存对象。</param>
/// <param name="FreshUntilUtc">新鲜数据有效截止时间。</param>
/// <param name="StaleUntilUtc">允许故障回退的截止时间。</param>
public sealed record BigScreenCacheEnvelope<T>(
    T Value,
    DateTimeOffset FreshUntilUtc,
    DateTimeOffset StaleUntilUtc);
