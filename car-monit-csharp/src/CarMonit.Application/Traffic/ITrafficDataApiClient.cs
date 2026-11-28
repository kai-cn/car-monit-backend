/**
 * @description 定义后台到 car-monit-api 的只读查询边界，后台不直接连接三张事实大表。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
namespace CarMonit.Application.Traffic;

/// <summary>通过 HTTP 查询 car-monit-api 三张车辆流水大表。</summary>
public interface ITrafficDataApiClient
{
    /// <summary>按时间和通用筛选条件查询门架抓拍、收费流水或历史轨迹。</summary>
    /// <param name="table">目标业务表类型。</param>
    /// <param name="query">时间、车牌、维度和页码条件。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>包含当前页 JSON 行和 API 分页元数据的响应。</returns>
    /// <exception cref="TrafficApiException">HTTP、API 业务码或网络调用失败时通过 Task 抛出。</exception>
    /// <exception cref="ArgumentException">查询时间、车牌或分页条件不符合大表门禁时同步抛出。</exception>
    /// <remarks>
    /// 异常机制：参数异常同步抛出；HTTP/JSON/业务错误通过 Task 状态传播；用户取消会传播 OperationCanceledException。
    /// 副作用：只发起只读 HTTP 查询；不会写数据库或提交导出任务。
    /// </remarks>
    Task<TrafficApiPage> QueryAsync(
        TrafficDataTable table,
        TrafficDataQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>使用 API V3 PIT + search_after 执行游标查询。</summary>
    /// <param name="table">目标业务表类型。</param>
    /// <param name="query">包含时间范围、维度编码、PIT 和 search_after 的请求。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>包含后续游标和当前页数据的响应。</returns>
    /// <exception cref="TrafficApiException">HTTP、API 业务码或网络调用失败时通过 Task 抛出。</exception>
    /// <exception cref="ArgumentException">深分页缺少 PIT/search_after 或维度名称尚未解析为编码时抛出。</exception>
    /// <remarks>
    /// 异常机制：参数异常同步抛出；HTTP/JSON/业务错误通过 Task 状态传播。
    /// 副作用：仅执行只读搜索；若 KeepPit=true，API 会短期保留一个 PIT 上下文，调用方必须在完成后关闭它。
    /// </remarks>
    Task<TrafficApiPage> QueryWithCursorAsync(
        TrafficDataTable table,
        TrafficDataQuery query,
        CancellationToken cancellationToken = default);
}
