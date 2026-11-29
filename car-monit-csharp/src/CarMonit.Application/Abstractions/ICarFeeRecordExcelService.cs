using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>定义收费关联记录的 XLSX 导出。</summary>
public interface ICarFeeRecordExcelService
{
    /// <summary>按 Java 导出字段顺序生成收费记录工作簿。</summary>
    /// <param name="query">与列表相同的筛选条件。</param>
    /// <param name="cancellationToken">数据库读取和工作簿生成取消信号。</param>
    /// <returns>可下载的 XLSX 内容。</returns>
    Task<CarFeeRecordExcelExport> ExportAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default);
}

/// <summary>收费记录 XLSX 附件。</summary>
/// <param name="Content">工作簿流；由 HTTP 响应层负责释放。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record CarFeeRecordExcelExport(Stream Content, string FileName);
