/*
 * @description 定义 BigScreen 与字典服务共享的字典版本主动失效端口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>递增 cm:{env}:dict:version:{domain} 跨实例字典版本。</summary>
public interface IDictVersionService
{
    /// <summary>原子递增字典版本并返回本次版本。</summary>
    /// <param name="domain">sysdict 或 plate_color 等域。</param>
    /// <param name="cancellationToken">Redis 操作取消信号。</param>
    /// <returns>单调递增版本号；Redis 不可用时返回节点本地单调值。</returns>
    Task<long> BumpAsync(string domain, CancellationToken cancellationToken = default);
}
