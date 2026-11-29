using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>定义确认补缴主单及相关状态变更的原子持久化边界。</summary>
public interface ICarConfimFreeRepository
{
    /// <summary>分页查询有效确认补缴单。</summary>
    Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>按主键读取确认补缴单。</summary>
    Task<CarConfimFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default);
    /// <summary>按异常流水 ID 集合查找已有补缴单。</summary>
    Task<IReadOnlyList<CarConfimFree>> FindByExceptionIdsAsync(IReadOnlyList<string> exceptionIds,CancellationToken cancellationToken=default);
    /// <summary>统计单车确认补缴数量和金额。</summary>
    Task<CarConfimFreeCount?> CountByPlateAsync(string carNo,string? status,CancellationToken cancellationToken=default);
    /// <summary>分页查询所有有效异常流水均已关闭的待关注车辆。</summary>
    Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryConcernedPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>事务保存主单、处理明细、异常状态和可疑车核实状态。</summary>
    Task<CarConfimFreeSaveResult> SaveAsync(
        CarConfimFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default);
    /// <summary>事务删除主单、级联删除明细并复位异常流水状态。</summary>
    Task<CarConfimFreeDeleteResult> DeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default);
}
