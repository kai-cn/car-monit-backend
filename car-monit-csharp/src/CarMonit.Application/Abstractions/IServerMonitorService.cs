/*
 * @description 定义与 Java ServerController 对齐的跨平台主机资源监控服务。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>提供主机 CPU、内存、运行时、系统和磁盘资源快照。</summary>
public interface IServerMonitorService
{
    /// <summary>采集当前主机资源信息。</summary>
    /// <param name="cancellationToken">CPU 采样等待和文件读取的取消信号。</param>
    /// <returns>字段形状与 Java Server/Cpu/Mem/Jvm/Sys/SysFileInfo 兼容的快照。</returns>
    /// <exception cref="OperationCanceledException">请求在采样过程中被取消时抛出。</exception>
    Task<ServerMonitorSnapshot> GetInfoAsync(CancellationToken cancellationToken = default);
}
