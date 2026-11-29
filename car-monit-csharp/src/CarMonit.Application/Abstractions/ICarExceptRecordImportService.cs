using System.IO;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义异常流水多级表头 XLSX 导入用例。</summary>
public interface ICarExceptRecordImportService
{
    /// <summary>校验并导入 Java carExceptExport.xlsx 多级表头工作簿。</summary>
    /// <param name="input">调用方拥有并负责关闭的 XLSX 源流。</param>
    /// <param name="userId">从已经验证的会话中解析的当前用户 ID。</param>
    /// <param name="epsId">当前用户单位 ID。</param>
    /// <param name="tenantId">当前用户租户 ID。</param>
    /// <param name="cancellationToken">文件解析、字典、收费站和数据库操作取消信号。</param>
    /// <returns>成功导入的流水和最多 100 条行级校验错误。</returns>
    /// <remarks>
    /// 所有格式、字典和金额/时间验证在写入前完成；写入阶段按车辆与流水逐条执行事务，
    /// 若数据库在中途故障，已提交的先前记录不会被自动回滚。
    /// </remarks>
    Task<CarExceptRecordImportResult> ImportAsync(
        Stream input, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);
}

/// <summary>异常流水导入结果。</summary>
/// <param name="Items">成功导入或更新的异常流水。</param>
/// <param name="Errors">Excel 行级验证/写入错误；最多 100 条。</param>
public sealed record CarExceptRecordImportResult(
    IReadOnlyList<CarExceptRecord> Items,
    IReadOnlyList<CarExceptRecordImportError> Errors);

/// <summary>异常流水导入错误。</summary>
/// <param name="RowNo">工作表实际行号（从 1 开始）。</param>
/// <param name="ColName">对应的原模板中文列标题。</param>
/// <param name="Message">供前端显示的校验说明。</param>
public sealed record CarExceptRecordImportError(int RowNo, string ColName, string Message);
