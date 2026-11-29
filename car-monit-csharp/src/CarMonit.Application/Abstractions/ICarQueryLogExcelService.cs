using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>定义基于 Java queryLog.xlsx 模板的查询日志导出用例。</summary>
public interface ICarQueryLogExcelService
{
    /// <summary>按筛选条件导出查询日志和模块字典标签。</summary>
    /// <param name="query">与查询日志列表一致的筛选条件。</param>
    /// <param name="cancellationToken">数据库读取和工作簿生成取消信号。</param>
    /// <returns>可下载的 XLSX 工作簿。</returns>
    Task<CarQueryLogExcelExport> ExportAsync(CarQueryLogQuery query, CancellationToken cancellationToken = default);
}

/// <summary>查询日志 XLSX 附件。</summary>
/// <param name="Content">工作簿内容流。</param>
/// <param name="FileName">下载文件名。</param>
public sealed record CarQueryLogExcelExport(Stream Content, string FileName);
