/*
 * @description 定义 backend 与 api 共享轻量 JSON 状态的 Redis 抽象，不承载事实流水。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Abstractions;

/// <summary>跨服务共享 JSON 缓存端口。</summary>
/// <remarks>只允许小型字典、配置、权限快照、幂等键、同步水位和短期任务状态；禁止缓存大表事实行。</remarks>
public interface ISharedJsonCache
{
    /// <summary>按共享键读取并反序列化 JSON 值。</summary>
    /// <typeparam name="T">目标对象类型。</typeparam>
    /// <param name="domain">共享域名，例如 dictionary/config/watermark。</param>
    /// <param name="id">该域中的对象标识，不可含冒号。</param>
    /// <param name="cancellationToken">取消信号；等待可被取消。</param>
    /// <returns>缓存未命中或 JSON null 时返回 null；命中时返回反序列化对象。</returns>
    /// <exception cref="ArgumentException">domain 或 id 不符合共享键格式时抛出。</exception>
    /// <exception cref="System.Text.Json.JsonException">缓存值不是有效 JSON 或与目标类型不兼容时抛出。</exception>
    /// <remarks>
    /// 异常机制：Redis/JSON 异常通过 ValueTask 传播；取消仅取消调用方等待，不保证撤销已经发送给 Redis 的命令。
    /// 副作用：只读 Redis 字符串键，不读写事实数据库。
    /// </remarks>
    ValueTask<T?> GetAsync<T>(
        string domain,
        string id,
        CancellationToken cancellationToken = default);

    /// <summary>序列化为 JSON 并设置共享缓存值及 TTL。</summary>
    /// <typeparam name="T">值类型。</typeparam>
    /// <param name="domain">共享域名，例如 dictionary/config/watermark。</param>
    /// <param name="id">该域中的对象标识，不可含冒号。</param>
    /// <param name="value">待缓存对象，不可为 null。</param>
    /// <param name="ttl">正数有效期；过期后 Redis 自动删除键。</param>
    /// <param name="cancellationToken">取消信号；等待可被取消。</param>
    /// <returns>表示写入已完成的异步操作。</returns>
    /// <exception cref="ArgumentException">domain 或 id 不符合共享键格式时抛出。</exception>
    /// <exception cref="ArgumentOutOfRangeException">ttl 非正数或 JSON 超过允许字节数时抛出。</exception>
    /// <remarks>
    /// 异常机制：序列化/Redis 异常通过 ValueTask 传播；取消不保证撤销已经发送的 Redis 写命令。
    /// 副作用：写入一个 Redis 字符串键并设置 TTL；不得把该缓存写入当作事实事务提交。
    /// </remarks>
    ValueTask SetAsync<T>(
        string domain,
        string id,
        T value,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);

    /// <summary>删除一个共享缓存键。</summary>
    /// <param name="domain">共享域名。</param>
    /// <param name="id">对象标识。</param>
    /// <param name="cancellationToken">取消信号。</param>
    /// <returns>表示删除操作已完成的异步操作。</returns>
    /// <exception cref="ArgumentException">domain 或 id 不符合共享键格式时抛出。</exception>
    /// <remarks>副作用：删除 Redis 键，不修改事实数据库。</remarks>
    ValueTask RemoveAsync(
        string domain,
        string id,
        CancellationToken cancellationToken = default);
}
