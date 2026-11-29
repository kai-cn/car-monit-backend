/*
 * @description 定义确认补缴、处理明细、PC 统计及收入明细的 XLSX 导出用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>确认补缴及堵漏增收工作簿导出服务。</summary>
public interface IReplenishmentExcelService
{
    /// <summary>导出确认补缴单列表或待关注车辆清单。</summary>
    Task<ReplenishmentExcelFile> ExportConfirmListAsync(CarConfimFree query,bool concerned,CancellationToken cancellationToken=default);
    /// <summary>导出补缴处理明细列表。</summary>
    Task<ReplenishmentExcelFile> ExportAduitListAsync(CarAduitFreeQuery query,CancellationToken cancellationToken=default);
    /// <summary>导出 PC 端按单位分组的逃费分类统计。</summary>
    Task<ReplenishmentExcelFile> ExportPcCarStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>导出 PC 端堵漏增收按单位统计。</summary>
    Task<ReplenishmentExcelFile> ExportIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
    /// <summary>导出分页查询结果所覆盖的堵漏增收明细。</summary>
    Task<ReplenishmentExcelFile> ExportIncomeDetailsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default);
}

/// <summary>生成的 XLSX 下载对象。</summary>
/// <param name="Content">工作簿流；响应完成后由 ASP.NET Core 负责释放。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record ReplenishmentExcelFile(Stream Content,string FileName);