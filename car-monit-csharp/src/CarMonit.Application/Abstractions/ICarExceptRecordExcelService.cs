using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义异常车辆流水原 Java XLSX 模板导出用例。</summary>
public interface ICarExceptRecordExcelService
{
    /// <summary>按默认异常流水列表条件导出原 exportCarExcept.xlsx 模板。</summary>
    /// <param name="query">默认列表筛选项。</param>
    /// <param name="organizationMode">false 使用 create_time DESC；true 使用 create_date 与 dif_amount DESC 单位模式。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>按 Java entitylist 21 列顺序填充的 XLSX 下载内容。</returns>
    /// <remarks>最多导出 10000 条，按 200 行分页读取避免一次性执行无界全表查询。</remarks>
    Task<CarExceptRecordExcelExport> ExportAsync(
        CarExceptRecordQuery query, bool organizationMode = false,
        CancellationToken cancellationToken = default);
}

/// <summary>异常流水 XLSX 下载内容。</summary>
/// <param name="Content">调用方负责释放的工作簿流。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record CarExceptRecordExcelExport(Stream Content, string FileName);
