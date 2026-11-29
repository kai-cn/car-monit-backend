/*
 * @description 复现 Java CarConfimFreeServiceImpl 的统计装配逻辑，并补齐字典零值类型。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>确认补缴、逃费审计、单位 PC 报表和堵漏增收统计服务。</summary>
/// <param name="repository">参数化统计 SQL 仓储。</param>
/// <param name="dictDataService">当前启用的逃费类型字典。</param>
public sealed class ReplenishmentStatisticsService(
    IReplenishmentStatisticsRepository repository,
    ISysDictDataService dictDataService) : IReplenishmentStatisticsService
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ReplenishmentEscapeStat>> GetEscapeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var grouped=await repository.GetEscapeStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        var byType=grouped.ToDictionary(item=>item.EscapedType??"",StringComparer.Ordinal);
        var dictionary=await dictDataService.FindByTypeAsync("escaped_type",cancellationToken).ConfigureAwait(false);
        if(dictionary.Count==0)return grouped;
        return dictionary.Select(item=>byType.TryGetValue(item.DictValue,out var value)
            ? new ReplenishmentEscapeStat
            {
                EscapedType=item.DictValue,
                EscapedTypeName=item.DictLabel,
                Number=value.Number,
                EscapedAmount=value.EscapedAmount
            }
            : new ReplenishmentEscapeStat
            {
                EscapedType=item.DictValue,
                EscapedTypeName=item.DictLabel,
                Number=0,
                EscapedAmount=0m
            }).ToArray();
    }

    /// <inheritdoc/>
    public Task<ReplenishmentSummaryStat> GetConfirmSummaryAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default) =>
        repository.GetConfirmSummaryAsync(query,cancellationToken);

    /// <inheritdoc/>
    public Task<ReplenishmentSummaryStat> GetAuditSummaryAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default) =>
        repository.GetAuditSummaryAsync(query,cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<PcCarStatistics>> GetPcCarStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default) =>
        repository.GetPcCarStatisticsAsync(query,cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ReplenishmentIncomeStat>> GetIncomeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default) =>
        repository.GetIncomeStatisticsAsync(query,cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<PcIncomeStatistics>> GetPcIncomeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default) =>
        repository.GetPcIncomeStatisticsAsync(query,cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<ReplenishmentIncomeDetail> Rows,long Total)> GetIncomeDetailsAsync(
        ReplenishmentStatisticsQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.GetIncomeDetailsAsync(query,Math.Max(1,pageNum),Math.Clamp(pageSize,1,200),cancellationToken);
}