/*
 * @description 定义与 Java LogAspect 对应的异步操作审计入队端口。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>将一个已经脱敏的管理操作审计记录放入有界队列。</summary>
public interface ISysOperLogAudit
{
    /// <summary>尝试入队一条操作审计记录。</summary>
    /// <param name="entry">已脱敏的操作日志记录。</param>
    /// <param name="cancellationToken">调用请求取消信号。</param>
    /// <returns>入队成功时 true；队列已满或服务已停止时 false。</returns>
    bool TryEnqueue(SysOperLog entry, CancellationToken cancellationToken = default);
}
