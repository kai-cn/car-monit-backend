/*
 * @description 定义可疑车辆人工核实业务状态机及提交后车辆缓存刷新。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>人工核实可疑车辆用例。</summary>
public interface ICarSuspiciousReviewService
{
    /// <summary>执行一次原子人工核实并在提交后刷新 API 共享车辆缓存。</summary>
    /// <param name="request">可疑主档 ID、人工核实结果和核实金额明细。</param>
    /// <param name="userId">当前认证用户。</param>
    /// <param name="epsId">当前认证单位。</param>
    /// <param name="tenantId">当前租户。</param>
    /// <param name="cancellationToken">事务和后续刷新取消令牌。</param>
    /// <returns>核实状态结果；包括数据库成功但 Redis 刷新失败时的警告。</returns>
    /// <remarks>
    /// 数据库写入由 repository 在同一事务完成；Redis 仅在 commit 成功之后刷新。
    /// 若 Redis 刷新失败，数据库核实保持成功，返回 CacheRefreshed=false，不能诱导客户端重放事务。
    /// </remarks>
    Task<CarSuspiciousReviewOutcome> ReviewAsync(
        CarSuspicious request,
        long userId,
        long? epsId,
        long? tenantId,
        CancellationToken cancellationToken = default);
}

/// <summary>人工核实 API 返回状态。</summary>
public sealed record CarSuspiciousReviewOutcome(
    bool Success,
    string Message,
    string? SuspiciousId,
    decimal EscapedAmount,
    string EscapedTypes,
    bool CacheRefreshed);
