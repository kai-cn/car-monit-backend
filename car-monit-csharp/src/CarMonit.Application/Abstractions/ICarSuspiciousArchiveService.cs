/*
 * @description 定义以中国时区当天零点减 30 天作为边界的可疑车辆归档用例。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆历史归档应用服务。</summary>
public interface ICarSuspiciousArchiveService
{
    /// <summary>将入口时间早于或等于最近 30 天窗口边界的候选记录迁移到历史表。</summary>
    /// <param name="cancellationToken">归档事务取消信号。</param>
    /// <returns>历史归档行数、清理行数及实际使用的中国时区截止时间。</returns>
    /// <remarks>
    /// 当前服务只执行一次归档，不自行安排 cron；由已迁移的 Quartz/Host scheduler 按 Java 原任务触发。
    /// 异常机制：数据库失败通过 Task 传播。副作用：current/back 两表原子写入，不触发 ES/Kafka/Redis。
    /// </remarks>
    Task<CarSuspiciousArchiveResult> ArchiveOlderThan30DaysAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>可疑车辆归档操作结果。</summary>
public sealed record CarSuspiciousArchiveResult(
    int ArchivedCount,
    int DeletedCurrentCount,
    DateTime CutoffChinaLocal);
