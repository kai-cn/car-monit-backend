/*
 * @description 定义后台向 car-monit-api 请求三张大表分组统计的 HTTP 端口。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>调用 API 的临时分组统计能力。</summary>
public interface ITrafficAggregationApiClient
{
    /// <summary>按维度返回指定时间窗的 Top-N 聚合计数。</summary>
    /// <param name="query">表类型、时间窗、分组列和可选筛选条件。</param>
    /// <param name="cancellationToken">请求取消信号。</param>
    /// <returns>分组值到计数的映射。</returns>
    /// <exception cref="ArgumentException">时间、分组维度或 Top-N 参数无效时同步抛出。</exception>
    /// <exception cref="TrafficApiException">API HTTP/业务错误、超时或返回结构无效时通过 Task 抛出。</exception>
    /// <remarks>
    /// 异常机制：参数校验异常同步抛出；网络和 JSON 错误通过 Task 传播；取消信号继续向 HttpClient 传递。
    /// 副作用：只执行一次 HTTP GET，不写事实数据库，不自动重试统计请求。
    /// </remarks>
    Task<TrafficAggregationResult> AggregateAsync(
        TrafficAggregationQuery query,
        CancellationToken cancellationToken = default);
}
