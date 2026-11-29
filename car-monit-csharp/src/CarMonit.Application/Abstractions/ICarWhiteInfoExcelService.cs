using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>定义白名单原始 XLSX 模板导出用例。</summary>
public interface ICarWhiteInfoExcelService
{
    /// <summary>按 Java carWhiteInfo.xlsx 模板导出筛选后的白名单档案。</summary>
    /// <param name="query">与白名单列表一致的筛选条件。</param>
    /// <param name="cancellationToken">数据库查询与工作簿生成取消信号。</param>
    /// <returns>可下载的 XLSX 流及文件名。</returns>
    /// <exception cref="ArgumentOutOfRangeException">匹配行数超过模板导出的 10000 行限制。</exception>
    Task<CarWhiteInfoExcelExport> ExportAsync(CarWhiteInfoQuery query, CancellationToken cancellationToken = default);
}

/// <summary>白名单 XLSX 导出结果。</summary>
/// <param name="Content">调用方负责释放的工作簿流。</param>
/// <param name="FileName">建议下载文件名。</param>
public sealed record CarWhiteInfoExcelExport(Stream Content, string FileName);
