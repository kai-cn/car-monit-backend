/*
 * @description 定义当前可疑车辆候选记录原子归档到历史表的持久化边界。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆 30 天历史归档仓储。</summary>
public interface ICarSuspiciousArchiveRepository
{
    /// <summary>在一个 MySQL 事务内先复制有效到期行，再删除该时间范围内所有当前行。</summary>
    /// <param name="cutoffLocal">Asia/Shanghai 本地时间；不含 UTC offset。</param>
    /// <param name="cancellationToken">数据库事务取消令牌。</param>
    /// <returns>复制到历史表的有效行数和从当前表删除的总行数。</returns>
    /// <exception cref="System.Data.Common.DbException">归档插入、删除或提交失败时传播异常，整个事务回滚。</exception>
    /// <remarks>
    /// Java Mapper 原逻辑只归档 del_flag='0' 行，但删除所有 in_time&lt;=cutoff 行（包括已软删除行）。
    /// 为兼容该历史语义，此接口保留同样的条件。归档使用 INSERT...SELECT，若历史 ID 已存在将触发冲突并回滚，不会覆盖旧记录。
    /// </remarks>
    Task<CarSuspiciousArchiveRepositoryResult> ArchiveBeforeAsync(
        DateTime cutoffLocal,
        CancellationToken cancellationToken = default);
}

/// <summary>可疑车辆归档写入结果。</summary>
/// <param name="ArchivedCount">复制到历史表的有效行数。</param>
/// <param name="DeletedCurrentCount">从当前表清理的所有到期行数。</param>
public sealed record CarSuspiciousArchiveRepositoryResult(
    int ArchivedCount,
    int DeletedCurrentCount);
