using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义 car_fee_record 的参数化 MySQL 持久化操作。</summary>
public interface ICarFeeRecordRepository
{
    /// <summary>按 Java Mapper 条件查询未逻辑删除的收费关联记录。</summary>
    Task<IReadOnlyList<CarFeeRecord>> QueryAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>分页查询未逻辑删除的收费关联记录及匹配总数。</summary>
    Task<(IReadOnlyList<CarFeeRecord> Rows, long Total)> QueryPageAsync(CarFeeRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按 ID 查询记录；遵循原 Java selectCarFeeRecordById，不附加 del_flag 过滤。</summary>
    Task<CarFeeRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>新增或修改记录，并在数据库事务内设置公共审计字段。</summary>
    /// <param name="item">待保存记录；新增时 ExceptId 必须有效，因数据库列为 NOT NULL。</param>
    /// <param name="userId">来自认证会话的用户 ID。</param>
    /// <param name="epsId">来自认证会话的单位 ID。</param>
    /// <param name="tenantId">来自认证会话的租户 ID。</param>
    /// <param name="cancellationToken">数据库事务取消信号。</param>
    /// <returns>保存后的 varchar(50) 记录 ID。</returns>
    Task<string> SaveAsync(CarFeeRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>将指定记录标记为逻辑删除。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
}
