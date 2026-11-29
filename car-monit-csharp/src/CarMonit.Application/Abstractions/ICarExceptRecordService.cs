using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>定义异常车辆流水查询、时间冲突保护和补缴关联删除保护。</summary>
public interface ICarExceptRecordService
{
    /// <summary>按默认列表条件查询异常流水。</summary>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default);
    /// <summary>按默认列表条件分页查询异常流水。</summary>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按单位列表 SQL 和差额倒序规则分页查询异常流水。</summary>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryOrganizationPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按异常流水主键读取详情。</summary>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>按车牌汇总有效异常流水数量及金额。</summary>
    Task<CarExceptRecordCount?> CountByPlateAsync(string carNo, string? status, CancellationToken cancellationToken = default);
    /// <summary>读取异常流水关联的有效补缴单 ID；无关联时返回 -1。</summary>
    Task<string> GetConfirmIdAsync(string exceptRecordId, CancellationToken cancellationToken = default);
    /// <summary>保存异常流水，检测同车牌时间区间重叠并同步车辆逃费摘要。</summary>
    Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>拒绝删除已关联补缴单的异常流水，否则执行软删除。</summary>
    Task<CarExceptRecordDeleteResult> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>按车辆档案 ID 硬删除其异常流水。</summary>
    Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default);
    /// <summary>批量更新异常流水补缴状态。</summary>
    Task<int> UpdateStatusAsync(IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default);
}
