/*
 * @description 定义对照 Java CarConfimFreeMapper/CarAduitFreeMapper 的统计 SQL 读取边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>补缴与逃费统计查询仓储。</summary>
public interface IReplenishmentStatisticsRepository
{
    /// <summary>按逃费类型统计异常流水差额和去重车牌数。</summary>
    Task<IReadOnlyList<ReplenishmentEscapeStat>> GetEscapeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>统计内部确认补缴总金额和去重车牌数。</summary>
    Task<ReplenishmentSummaryStat> GetConfirmSummaryAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>统计异常流水逃费总额及涉及车牌数。</summary>
    Task<ReplenishmentSummaryStat> GetAuditSummaryAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>按单位和逃费类型聚合 PC 车辆统计。</summary>
    Task<IReadOnlyList<PcCarStatistics>> GetPcCarStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>按所/站维度统计内部确认单与处理明细的增收金额。</summary>
    Task<IReadOnlyList<ReplenishmentIncomeStat>> GetIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>按机构统计收费处理明细与确认单金额。</summary>
    Task<IReadOnlyList<PcIncomeStatistics>> GetPcIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>查询补缴处理/确认单合并明细。</summary>
    Task<(IReadOnlyList<ReplenishmentIncomeDetail> Rows,long Total)> GetIncomeDetailsAsync(ReplenishmentStatisticsQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
}