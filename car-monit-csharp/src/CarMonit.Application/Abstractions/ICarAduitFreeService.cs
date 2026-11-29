using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>定义补缴处理明细业务用例。</summary>
public interface ICarAduitFreeService
{
    /// <summary>分页查询补缴处理明细。</summary>
    Task<(IReadOnlyList<CarAduitFree> Rows,long Total)> QueryPageAsync(CarAduitFreeQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>读取明细详情。</summary>
    Task<CarAduitFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default);
    /// <summary>保存明细。</summary>
    Task<string> SaveAsync(CarAduitFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default);
    /// <summary>软删除明细。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default);
}
