/*
 * @description 定义按 Java carSplitRecord.xlsx 模板导出拆分流水管理记录。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>拆分流水原始模板 XLSX 导出端口。</summary>
public interface ICarSplitRecordExcelService
{
    /// <summary>按列表相同条件导出，最多 10000 行。</summary>
    /// <param name="query">拆分流水筛选条件。</param>
    /// <param name="cancellationToken">读取和生成工作簿取消令牌。</param>
    /// <returns>可下载的 XLSX 文件流。</returns>
    Task<CarSplitRecordExcelExport> ExportAsync(CarSplitRecordQuery query, CancellationToken cancellationToken = default);
}

/// <summary>拆分流水 XLSX 导出附件。</summary>
/// <param name="Content">工作簿流。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record CarSplitRecordExcelExport(Stream Content, string FileName);
