/*
 * @description 定义跨 API 实例一致的 Redis 固定窗口限流端口。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Application.Abstractions;

/// <summary>按用户和操作维度执行分布式速率限制。</summary>
public interface IExportRateLimiter
{
    /// <summary>尝试获取一个固定窗口请求名额。</summary>
    /// <param name="key">服务端生成的限流键，不含用户可控 SQL 或 Redis 命令片段。</param>
    /// <param name="limit">窗口内允许的最大次数。</param>
    /// <param name="window">窗口长度，必须为正数。</param>
    /// <param name="cancellationToken">Redis 操作取消令牌。</param>
    /// <returns>尚未超过 limit 时 true；超过时 false。</returns>
    /// <exception cref="InvalidOperationException">Redis 限流存储不可用时抛出，调用方必须 fail-closed。</exception>
    Task<bool> TryAcquireAsync(
        string key,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken = default);
}
