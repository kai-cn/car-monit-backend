using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆预警记录 EasyPOI 模板导出用例。</summary>
public interface ICarWarningInfoExcelService
{
    /// <summary>按原 carWarningInfo.xlsx 模板导出筛选的预警记录。</summary>
    /// <param name="query">与预警列表相同的筛选条件。</param>
    /// <param name="cancellationToken">数据库读取和工作簿生成取消信号。</param>
    /// <returns>原模板列顺序的 XLSX 工作簿流及文件名。</returns>
    /// <exception cref="ArgumentOutOfRangeException">查询结果超过 10000 条时抛出。</exception>
    Task<CarWarningInfoExcelExport> ExportAsync(CarWarningInfoQuery query, CancellationToken cancellationToken = default);
}

/// <summary>预警记录 XLSX 下载结果。</summary>
/// <param name="Content">调用方负责释放的工作簿流。</param>
/// <param name="FileName">建议下载文件名。</param>
public sealed record CarWarningInfoExcelExport(Stream Content, string FileName);
