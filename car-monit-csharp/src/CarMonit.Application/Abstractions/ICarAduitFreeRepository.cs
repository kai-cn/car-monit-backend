using CarMonit.Domain.Replenishments;
using System.Data.Common;

namespace CarMonit.Application.Abstractions;

/// <summary>定义补缴处理明细查询和持久化边界。</summary>
public interface ICarAduitFreeRepository
{
    /// <summary>分页查询有效补缴处理明细。</summary>
    Task<(IReadOnlyList<CarAduitFree> Rows,long Total)> QueryPageAsync(
        CarAduitFreeQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>按主键读取补缴处理明细。</summary>
    Task<CarAduitFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default);
    /// <summary>新增或修改单条补缴处理明细。</summary>
    Task<string> SaveAsync(CarAduitFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default);
    /// <summary>按 ID 软删除明细。</summary>
    Task<int> SoftDeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default);
    /// <summary>在调用方事务内物理删除指定确认单的所有明细。</summary>
    Task<int> HardDeleteByConfirmIdAsync(string confirmId,DbTransaction transaction,CancellationToken cancellationToken=default);
}
