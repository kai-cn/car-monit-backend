/*
 * @description 为后台业务提供统一的大表查询、分组统计和异步导出应用服务。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>后台大表查询应用服务。</summary>
/// <param name="queryClient">car-monit-api 列表/游标查询客户端。</param>
/// <param name="aggregationClient">car-monit-api 分组统计客户端。</param>
/// <param name="exportClient">car-monit-api 异步导出客户端。</param>
/// <param name="fullExportApprovalPolicy">全字段导出审批策略，默认策略在安全门禁迁移前拒绝 full 请求。</param>
public sealed class TrafficDataQueryService(
    ITrafficDataApiClient queryClient,
    ITrafficAggregationApiClient aggregationClient,
    ITrafficExportApiClient exportClient,
    IFullExportApprovalPolicy fullExportApprovalPolicy)
{
    /// <summary>获取门架抓拍流水列表。</summary>
    /// <param name="query">带必填时间范围的抓拍筛选条件。</param>
    /// <param name="cancellationToken">HTTP 请求取消信号。</param>
    /// <returns>API 返回的抓拍行和分页元数据。</returns>
    public Task<TrafficApiPage> QuerySnapshotAsync(
        TrafficDataQuery query,
        CancellationToken cancellationToken = default) =>
        queryClient.QueryAsync(TrafficDataTable.Snapshot, query, cancellationToken);

    /// <summary>获取收费流水列表。</summary>
    /// <param name="query">带必填时间范围的收费筛选条件；车牌保留颜色后缀。</param>
    /// <param name="cancellationToken">HTTP 请求取消信号。</param>
    /// <returns>API 返回的收费行和分页元数据。</returns>
    public Task<TrafficApiPage> QueryFeeAsync(
        TrafficDataQuery query,
        CancellationToken cancellationToken = default) =>
        queryClient.QueryAsync(TrafficDataTable.Fee, query, cancellationToken);

    /// <summary>获取历史车辆轨迹列表。</summary>
    /// <param name="query">带必填时间范围的车牌或维度筛选条件。</param>
    /// <param name="cancellationToken">HTTP 请求取消信号。</param>
    /// <returns>API 返回的轨迹行和分页元数据。</returns>
    public Task<TrafficApiPage> QueryTrailAsync(
        TrafficDataQuery query,
        CancellationToken cancellationToken = default) =>
        queryClient.QueryAsync(TrafficDataTable.Trail, query, cancellationToken);

    /// <summary>执行 PIT + search_after 深分页。</summary>
    /// <param name="table">目标表。</param>
    /// <param name="query">包含 PIT/search_after 与已解析维度编码的请求。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>当前页和续页游标。</returns>
    /// <exception cref="ArgumentException">维度名称没有先被解析为编码时抛出。</exception>
    /// <remarks>只发起只读 HTTP POST，不写事实数据库；PIT 生命周期由 API 管理。</remarks>
    public Task<TrafficApiPage> QueryNextPageAsync(
        TrafficDataTable table,
        TrafficDataQuery query,
        CancellationToken cancellationToken = default) =>
        queryClient.QueryWithCursorAsync(table, query, cancellationToken);

    /// <summary>执行大屏临时分组统计。</summary>
    /// <param name="query">分组列、时间范围和可选模糊过滤。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>维度值与聚合计数映射。</returns>
    public Task<TrafficAggregationResult> AggregateAsync(
        TrafficAggregationQuery query,
        CancellationToken cancellationToken = default) =>
        aggregationClient.AggregateAsync(query, cancellationToken);

    /// <summary>提交异步展示字段或全字段导出。</summary>
    /// <param name="request">导出字段、时间范围、模式和筛选条件。</param>
    /// <param name="cancellationToken">提交请求取消信号。</param>
    /// <returns>API 创建的任务标识。</returns>
    /// <remarks>全字段导出必须先经业务审批与权限校验；API 提交 POST 不自动重试。</remarks>
    public async Task<TrafficExportTask> SubmitExportAsync(
        TrafficExportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Mode.Equals("full", StringComparison.OrdinalIgnoreCase))
        {
            await fullExportApprovalPolicy.EnsureApprovedAsync(request, cancellationToken);
        }

        return await exportClient.SubmitAsync(request, cancellationToken);
    }

    /// <summary>查询异步导出任务状态。</summary>
    /// <param name="taskId">API 返回的任务 ID。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>导出进度和文件分片信息。</returns>
    public Task<TrafficExportTaskStatus> GetExportStatusAsync(
        string taskId,
        CancellationToken cancellationToken = default) =>
        exportClient.GetStatusAsync(taskId, cancellationToken);

    /// <summary>获取异步导出文件流。</summary>
    /// <param name="taskId">已完成任务的 ID。</param>
    /// <param name="cancellationToken">下载请求取消信号。</param>
    /// <returns>需要调用方释放的 gzip 下载对象。</returns>
    public Task<TrafficExportDownload> DownloadExportAsync(
        string taskId,
        CancellationToken cancellationToken = default) =>
        exportClient.DownloadAsync(taskId, cancellationToken);
}
