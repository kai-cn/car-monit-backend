/*
 * @description 定义 car_split_record 管理记录的参数化 MySQL 持久化边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>拆分流水 Repository。</summary>
public interface ICarSplitRecordRepository
{
    /// <summary>按 Java Mapper 筛选条件查询有效拆分记录。</summary>
    Task<IReadOnlyList<CarSplitRecord>> QueryAsync(CarSplitRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询有效拆分记录及匹配总数。</summary>
    Task<(IReadOnlyList<CarSplitRecord> Rows, long Total)> QueryPageAsync(CarSplitRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 读取记录，不额外过滤 Java selectById 可见的软删除行。</summary>
    Task<CarSplitRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>在事务内新增或修改拆分流水记录。</summary>
    Task<string> SaveAsync(CarSplitRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>批量逻辑删除记录。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
