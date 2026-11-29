using CarMonit.Domain.Replenishments;

namespace CarMonit.Application.Abstractions;

/// <summary>定义确认补缴单与异常流水之间的聚合业务用例。</summary>
public interface ICarConfimFreeService
{
    /// <summary>分页查询确认补缴单。</summary>
    Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryPageAsync(CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>读取确认补缴详情及处理明细。</summary>
    Task<CarConfimFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default);
    /// <summary>查询已引用指定异常流水的有效确认单。</summary>
    Task<IReadOnlyList<CarConfimFree>> FindByExceptionIdsAsync(IReadOnlyList<string> exceptionIds,CancellationToken cancellationToken=default);
    /// <summary>统计单车确认补缴数量和金额。</summary>
    Task<CarConfimFreeCount?> CountByPlateAsync(string carNo,string? status,CancellationToken cancellationToken=default);
    /// <summary>分页查询待关注车辆。</summary>
    Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryConcernedPageAsync(CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default);
    /// <summary>校验金额及重复引用后原子保存确认单。</summary>
    Task<CarConfimFreeSaveResult> SaveAsync(CarConfimFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default);
    /// <summary>批量删除确认单并复位异常流水状态。</summary>
    Task<CarConfimFreeDeleteResult> DeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default);
}
