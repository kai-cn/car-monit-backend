/*
 * @description 定义异常流水批量删除的成功、已补缴阻止和记录不存在状态。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Abstractions;

/// <summary>异常流水批量删除业务状态。</summary>
public enum CarExceptRecordDeleteStatus
{
    /// <summary>未关联补缴单且删除成功。</summary>
    Deleted = 0,
    /// <summary>至少一条流水已被有效补缴单引用。</summary>
    BlockedByConfirmation = 1,
    /// <summary>指定 ID 均不存在或已软删除。</summary>
    NotFound = 2
}

/// <summary>异常流水删除操作结果。</summary>
/// <param name="Status">删除状态。</param>
/// <param name="AffectedRows">软删除影响行数。</param>
public sealed record CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus Status, int AffectedRows);