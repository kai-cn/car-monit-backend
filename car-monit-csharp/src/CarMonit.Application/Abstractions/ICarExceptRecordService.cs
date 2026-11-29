/*
 * @description 定义异常追缴流水查询应用服务端口；写入命令由核实/导入业务事务独立负责。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>异常追缴记录查询服务接口。</summary>
public interface ICarExceptRecordService
{
    /// <summary>按默认列表条件查询异常流水。</summary>
    /// <param name="query">Mapper 查询字段和筛选条件。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>匹配的异常追缴流水列表。</returns>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(
        CarExceptRecordQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>按默认列表条件分页查询异常流水。</summary>
    /// <param name="query">Mapper 查询字段和筛选条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页大小；实现限制在 1–200。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>当前页结果与满足相同条件的总记录数。</returns>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(
        CarExceptRecordQuery query,
        int pageNum,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>按异常流水主键读取详情。</summary>
    /// <param name="id">异常流水 ID。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>找到时返回异常流水；无记录时返回 null。</returns>
    Task<CarExceptRecord?> FindByIdAsync(
        string id,
        CancellationToken cancellationToken = default);
}
