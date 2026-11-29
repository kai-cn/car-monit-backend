using System.IO;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义车辆档案 XLSX 模板导入/导出用例。</summary>
public interface ICarInfoExcelService
{
    /// <summary>按 Java carInfo.xlsx 模板导出车辆数据。</summary>
    /// <param name="query">与车辆列表相同的筛选条件。</param>
    /// <param name="cancellationToken">数据库查询和工作簿生成取消信号。</param>
    /// <returns>可下载 XLSX 内容和安全文件名。</returns>
    /// <exception cref="ArgumentOutOfRangeException">筛选结果超过最大导出行数时抛出。</exception>
    /// <remarks>导出用分页读取限制内存；字典字段转换为当前启用字典标签。</remarks>
    Task<CarInfoExcelExport> ExportAsync(CarInfo query, CancellationToken cancellationToken = default);

    /// <summary>校验并导入 Java carInfo.xlsx 模板中的车辆档案。</summary>
    /// <param name="input">调用方拥有并负责关闭的 XLSX 源流。</param>
    /// <param name="userId">由登录会话解析的当前用户 ID。</param>
    /// <param name="epsId">由登录会话解析的所属单位 ID。</param>
    /// <param name="cancellationToken">文件解析、字典和数据库操作取消信号。</param>
    /// <returns>成功写入的车辆档案及最多 100 条验证错误。</returns>
    /// <exception cref="InvalidDataException">工作簿结构、表头、文件内容或行数超出支持范围时抛出。</exception>
    /// <remarks>所有行格式与字典验证在写入前完成；随后按车牌逐条执行单行事务，数据库故障可能产生部分导入。</remarks>
    Task<CarInfoExcelImportResult> ImportAsync(
        Stream input, long userId, long? epsId, CancellationToken cancellationToken = default);
}

/// <summary>车辆档案 XLSX 下载内容。</summary>
/// <param name="Content">调用方负责释放的工作簿流。</param>
/// <param name="FileName">导出文件名。</param>
public sealed record CarInfoExcelExport(Stream Content, string FileName);

/// <summary>车辆档案导入操作结果。</summary>
/// <param name="Items">成功写入的车辆；验证错误非空时该列表为空。</param>
/// <param name="Errors">按工作表实际行号定位的错误；最多 100 条。</param>
public sealed record CarInfoExcelImportResult(
    IReadOnlyList<CarInfo> Items,
    IReadOnlyList<CarInfoExcelImportError> Errors);

/// <summary>Excel 导入行级错误。</summary>
/// <param name="RowNo">Excel 中从 1 开始的实际行号。</param>
/// <param name="ColName">对应的中文列标题。</param>
/// <param name="Message">可展示给用户的验证错误。</param>
public sealed record CarInfoExcelImportError(int RowNo, string ColName, string Message);
