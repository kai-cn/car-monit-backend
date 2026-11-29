/*
 * @description 定义异常追缴流水的只读列表、分页和详情仓储边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>异常追缴记录仓储接口。</summary>
public interface ICarExceptRecordRepository
{
    /// <summary>按 Mapper 筛选条件查询异常追缴记录。</summary>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询异常追缴记录。</summary>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键查询单条异常追缴记录。</summary>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
}

/// <summary>异常追缴记录查询服务。</summary>
public interface ICarExceptRecordService
{
    /// <summary>查询异常追缴列表。</summary>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询异常追缴列表。</summary>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键查询详情。</summary>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
}
