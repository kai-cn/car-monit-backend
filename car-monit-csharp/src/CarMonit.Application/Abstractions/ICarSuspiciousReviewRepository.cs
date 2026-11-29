/*
 * @description 定义跨 car_suspicious、核实子表、异常流水和 car_info 的单事务核实用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>可疑车辆人工核实事务仓储。</summary>
public interface ICarSuspiciousReviewRepository
{
    /// <summary>原子完成可疑车辆核实、核实明细替换、异常流水生成和车辆档案补建。</summary>
    /// <param name="request">提交的核实主档字段及人工核实明细。</param>
    /// <param name="userId">已认证用户 ID。</param>
    /// <param name="epsId">已认证单位 ID。</param>
    /// <param name="tenantId">已认证租户 ID。</param>
    /// <param name="cancellationToken">业务数据库事务取消令牌。</param>
    /// <returns>当前主档 ID、聚合逃费金额及类型；业务状态不允许核实时返回明确失败结果。</returns>
    /// <remarks>
    /// 异常机制：SQL、唯一约束和事务异常由 Task 传播并回滚所有写入；业务状态错误以 Success=false 返回。
    /// 副作用：一个 MySQL 事务中删除旧核实/异常行、插入新行、补建 car_info 并更新 car_suspicious。
    /// Redis 更新不在数据库事务内，由调用方在 commit 成功后执行。
    /// </remarks>
    Task<CarSuspiciousReviewResult> ReviewAsync(
        CarSuspicious request,
        long userId,
        long? epsId,
        long? tenantId,
        CancellationToken cancellationToken = default);
}

/// <summary>人工核实事务结果。</summary>
/// <param name="Success">事务业务是否成功。</param>
/// <param name="Message">可供业务展示的结果消息。</param>
/// <param name="SuspiciousId">核实的可疑车辆记录 ID。</param>
/// <param name="EscapedAmount">核实明细差额合计。</param>
/// <param name="EscapedTypes">核实明细逃费类型去重列表。</param>
public sealed record CarSuspiciousReviewResult(
    bool Success,
    string Message,
    string? SuspiciousId,
    decimal EscapedAmount,
    string EscapedTypes);
