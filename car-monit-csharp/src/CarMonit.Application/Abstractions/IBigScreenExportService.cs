/*
 * @description 定义 Java BigScreenExportController 的 API-first 导出任务管理用例。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Traffic;

namespace CarMonit.Application.Abstractions;

/// <summary>负责导出任务提交、归属验证、状态轮询、重试和签名下载。</summary>
public interface IBigScreenExportService
{
    /// <summary>提交展示字段导出。</summary>
    Task<BigScreenExportTaskMetadata> SubmitDisplayAsync(
        TrafficExportRequest request,
        BigScreenExportCaller caller,
        CancellationToken cancellationToken = default);

    /// <summary>提交全字段导出；必须通过已审批凭证，当前安全默认策略会拒绝。</summary>
    Task<BigScreenExportTaskMetadata> SubmitFullAsync(
        TrafficExportRequest request,
        BigScreenExportCaller caller,
        CancellationToken cancellationToken = default);

    /// <summary>读取任务状态；普通用户只能访问自己的任务。</summary>
    Task<(BigScreenExportTaskMetadata Metadata, TrafficExportTaskStatus Status)> GetStatusAsync(
        string taskId,
        BigScreenExportCaller caller,
        CancellationToken cancellationToken = default);

    /// <summary>失败/取消/暂停任务按原查询重新提交新任务 ID。</summary>
    Task<BigScreenExportTaskMetadata> RetryAsync(
        string taskId,
        BigScreenExportCaller caller,
        bool resume,
        CancellationToken cancellationToken = default);

    /// <summary>生成 15 分钟 HMAC 下载票据；仅已完成且归属验证通过的任务可签发。</summary>
    Task<BigScreenExportDownloadInfo> CreateDownloadInfoAsync(
        string taskId,
        BigScreenExportCaller caller,
        CancellationToken cancellationToken = default);

    /// <summary>校验下载票据后以 API 流式下载代理文件。</summary>
    Task<TrafficExportDownload> DownloadAsync(
        string taskId,
        string downloadToken,
        BigScreenExportCaller caller,
        CancellationToken cancellationToken = default);
}
