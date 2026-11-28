/*
 * @description 定义后台异步提交大表导出、查询任务状态和代理下载文件的 API 端口。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>调用 car-monit-api 的异步大表导出能力。</summary>
public interface ITrafficExportApiClient
{
    /// <summary>提交异步导出任务。</summary>
    /// <param name="request">导出表、时间窗、展示/全字段模式、字段和模糊筛选。</param>
    /// <param name="cancellationToken">提交请求取消信号。</param>
    /// <returns>API 生成的任务 ID 和当前状态。</returns>
    /// <exception cref="ArgumentException">时间窗、导出模式或筛选字段不合法时同步抛出。</exception>
    /// <exception cref="TrafficApiException">HTTP/API 返回错误、超时或连接失败时通过 Task 抛出。</exception>
    /// <remarks>
    /// 异常机制：网络/HTTP/JSON 异常通过 Task 传播，取消信号向下传递。
    /// 副作用：创建一个异步导出任务，会占用 API 导出队列与后端存储；该 POST 不自动重试，避免重复创建任务。
    /// 全字段模式必须在上层完成业务审批和权限校验后才能调用。
    /// </remarks>
    Task<TrafficExportTask> SubmitAsync(
        TrafficExportRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>查询异步导出任务状态。</summary>
    /// <param name="taskId">API 返回的任务 ID。</param>
    /// <param name="cancellationToken">状态轮询取消信号。</param>
    /// <returns>任务状态、已导出行数和文件分片数量。</returns>
    /// <exception cref="ArgumentException">taskId 为空或含非法字符时同步抛出。</exception>
    /// <exception cref="TrafficApiException">任务不存在或 API 连接失败时通过 Task 抛出。</exception>
    /// <remarks>只读 HTTP GET，无数据库写操作；调用方应按退避策略轮询，不要高频忙等。</remarks>
    Task<TrafficExportTaskStatus> GetStatusAsync(
        string taskId,
        CancellationToken cancellationToken = default);

    /// <summary>以流方式下载导出文件，避免把大文件完整加载进内存。</summary>
    /// <param name="taskId">已完成导出任务的 ID。</param>
    /// <param name="cancellationToken">建立下载连接和读取响应头的取消信号。</param>
    /// <returns>持有 HTTP 响应生命周期的可释放文件流。</returns>
    /// <exception cref="ArgumentException">taskId 不合法时同步抛出。</exception>
    /// <exception cref="TrafficApiException">任务未完成、文件不存在或 API 下载失败时通过 Task 抛出。</exception>
    /// <remarks>
    /// 异常机制：建立响应/读取响应头的错误通过 Task 传播；返回后读取流的 IO 错误由 Stream 抛出。
    /// 副作用：只读 API 下载；调用方必须 Dispose 返回对象以释放 HTTP 响应和连接。
    /// </remarks>
    Task<TrafficExportDownload> DownloadAsync(
        string taskId,
        CancellationToken cancellationToken = default);
}
