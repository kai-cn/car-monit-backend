/*
 * @description 定义按 Java car_list/car_list_jc/car_list_version 协议刷新跨服务车辆档案快照。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>刷新 car-monit-api 共享消费的车辆档案 Redis 快照。</summary>
public interface ICarInfoRedisSnapshotRefresher
{
    /// <summary>以同一 Redis MULTI/EXEC 原子更新三个无 TTL 快照键。</summary>
    /// <param name="cancellationToken">车辆查询和 Redis 操作取消令牌。</param>
    /// <returns>三个共享键是否全部写入成功。</returns>
    /// <remarks>
    /// 异常机制：Redis/查询异常通过 Task 传播；主业务核实事务已在调用前提交，不会被本方法回滚。
    /// 副作用：覆盖 car_list_jc、car_list、car_list_version；按 Java 契约不设置 TTL。
    /// </remarks>
    Task RefreshAsync(CancellationToken cancellationToken = default);
}
