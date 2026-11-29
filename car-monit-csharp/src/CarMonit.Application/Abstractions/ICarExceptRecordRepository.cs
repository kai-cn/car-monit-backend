using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义异常流水 MySQL 查询和业务事务边界。</summary>
public interface ICarExceptRecordRepository
{
    /// <summary>按默认列表或单位列表规则查询异常流水。</summary>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(
        CarExceptRecordQuery query, bool organizationMode = false, CancellationToken cancellationToken = default);

    /// <summary>分页查询异常流水及筛选结果总数。</summary>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, bool organizationMode = false,
        CancellationToken cancellationToken = default);

    /// <summary>按主键读取异常流水详情。</summary>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>按车牌汇总未删除异常流水数量和金额。</summary>
    Task<CarExceptRecordCount?> CountByPlateAsync(
        string carNo, string? status, CancellationToken cancellationToken = default);

    /// <summary>查询异常流水对应的第一条有效补缴单 ID；不存在时返回 null。</summary>
    Task<string?> FindConfirmIdAsync(string exceptRecordId, CancellationToken cancellationToken = default);

    /// <summary>事务式检查时间重叠、保存流水并刷新该车 car_info 逃费摘要。</summary>
    Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default);

    /// <summary>同一事务内检查有效补缴引用，拒绝删除已补缴流水，否则软删除并刷新车辆汇总。</summary>
    Task<CarExceptRecordDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default);

    /// <summary>按车辆 ID 硬删除异常流水并刷新该车档案汇总。</summary>
    Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default);

    /// <summary>批量更新异常流水的补缴状态。</summary>
    Task<int> UpdateStatusAsync(
        IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default);
}
