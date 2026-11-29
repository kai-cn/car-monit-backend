using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>定义常用路线明细 ExcelUtil 兼容导出。</summary>
public interface ICarRouteDetailExcelService
{
    /// <summary>按 Java @Excel 字段顺序输出路线明细 XLSX。</summary>
    /// <param name="query">与列表相同的筛选条件。</param>
    /// <param name="cancellationToken">数据库读取和工作簿生成取消信号。</param>
    /// <returns>可下载工作簿；最多 10000 行。</returns>
    Task<CarRouteDetailExcelExport> ExportAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default);
}

/// <summary>路线明细 XLSX 附件。</summary>
/// <param name="Content">工作簿流。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record CarRouteDetailExcelExport(Stream Content, string FileName);
