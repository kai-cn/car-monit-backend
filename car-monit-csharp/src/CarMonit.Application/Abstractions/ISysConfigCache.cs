/*
 * @description 定义 Java sys_config:{configKey} 兼容缓存端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>参数配置 Redis 缓存；键名必须兼容 Java Constants.SYS_CONFIG_KEY。</summary>
public interface ISysConfigCache
{
    /// <summary>读取参数值；缓存不存在时返回 null。</summary>
    Task<string?> GetAsync(string configKey, CancellationToken cancellationToken = default);
    /// <summary>无过期时间写入参数值，兼容 Java 参数缓存。</summary>
    Task SetAsync(string configKey, string value, CancellationToken cancellationToken = default);
    /// <summary>删除一个参数缓存键。</summary>
    Task RemoveAsync(string configKey, CancellationToken cancellationToken = default);
    /// <summary>批量删除已知配置键，避免对 Redis 执行 KEYS/全库扫描。</summary>
    Task RemoveManyAsync(IReadOnlyList<string> configKeys, CancellationToken cancellationToken = default);
}
