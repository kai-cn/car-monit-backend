/*
 * @description 定义使用 Java carRouterInfo.xlsx 模板导出的路线主档 Excel 服务。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>常用路线主档 Excel 导出端口。</summary>
public interface ICarRouteInfoExcelService
{
    /// <summary>按列表查询条件导出原始 EasyPOI 模板。</summary>
    /// <param name="query">与 /manager/routeinfo/list 相同的筛选条件。</param>
    /// <param name="cancellationToken">查询和文件生成取消信号。</param>
    /// <returns>最多 10000 行的 XLSX 文件流。</returns>
    Task<CarRouteInfoExcelExport> ExportAsync(CarRouteInfoQuery query, CancellationToken cancellationToken = default);
}

/// <summary>常用路线主档 XLSX 导出文件。</summary>
public sealed record CarRouteInfoExcelExport(Stream Content, string FileName);
