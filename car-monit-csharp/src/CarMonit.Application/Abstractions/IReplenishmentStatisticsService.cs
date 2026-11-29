/*
 * @description 定义确认补缴和堵漏增收各类 PC 统计报表用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>补缴统计业务服务。</summary>
public interface IReplenishmentStatisticsService
{
    /// <summary>逃费类型统计，含 API 字典定义的零值类型行。</summary>
    Task<IReadOnlyList<ReplenishmentEscapeStat>> GetEscapeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>内部确认补缴金额及车牌统计。</summary>
    Task<ReplenishmentSummaryStat> GetConfirmSummaryAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>逃费审计金额及车牌统计。</summary>
    Task<ReplenishmentSummaryStat> GetAuditSummaryAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>PC 车辆逃费类型分单位统计。</summary>
    Task<IReadOnlyList<PcCarStatistics>> GetPcCarStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>堵漏增收按单位汇总。</summary>
    Task<IReadOnlyList<ReplenishmentIncomeStat>> GetIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>PC 堵漏增收统计。</summary>
    Task<IReadOnlyList<PcIncomeStatistics>> GetPcIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>堵漏增收明细。</summary>
    Task<(IReadOnlyList<ReplenishmentIncomeDetail> Rows,long Total)> GetIncomeDetailsAsync(ReplenishmentStatisticsQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
}