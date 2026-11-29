/*
 * @description 定义异常追缴流水查询、分页与原子保存仓储边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>异常追缴记录仓储接口。</summary>
public interface ICarExceptRecordRepository
{
    /// <summary>按 Mapper 筛选条件查询有效异常流水。</summary>
    /// <param name="query">查询条件。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>查询结果。</returns>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default);

    /// <summary>按默认排序分页查询异常流水。</summary>
    /// <param name="query">查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页大小。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>分页结果。</returns>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按机构范围和差额倒序分页查询异常流水。</summary>
    /// <param name="query">包含 OrgId 的查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页大小。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>分页结果。</returns>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryOrganizationPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按主键读取记录。</summary>
    /// <param name="id">异常流水 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>记录或 null。</returns>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>执行时间冲突检查、流水 upsert 和车辆摘要刷新。</summary>
    /// <param name="item">异常流水实体。</param>
    /// <param name="userId">操作者 ID。</param>
    /// <param name="epsId">管理中心 ID。</param>
    /// <param name="tenantId">租户 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>保存状态和记录 ID。</returns>
    Task<CarExceptRecordSaveResult> SaveAsync(CarExceptRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>按车牌统计有效异常流水数量与金额。</summary>
    Task<CarExceptRecord?> CountByPlateAsync(string carNo, string? status = null, CancellationToken cancellationToken = default);
    /// <summary>读取异常流水当前的有效补缴单 ID；不存在时返回 -1。</summary>
    Task<string> GetConfirmIdAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>事务检查补缴关联后批量软删除异常流水。</summary>
    Task<CarExceptRecordDeleteResult> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);
    /// <summary>按车辆 ID 物理删除异常流水。</summary>
    Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default);
    /// <summary>批量更新异常流水的补缴状态。</summary>
    Task<int> UpdateStatusAsync(IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default);
}