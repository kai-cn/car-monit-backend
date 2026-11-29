/*
 * @description 定义异常追缴流水查询、机构分页与导入保存应用服务端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Abstractions;

/// <summary>异常追缴记录查询与导入保存服务接口。</summary>
public interface ICarExceptRecordService
{
    /// <summary>按筛选条件查询有效异常流水。</summary>
    /// <param name="query">Mapper 查询条件。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>匹配的异常流水。</returns>
    Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default);

    /// <summary>按创建时间倒序分页查询有效异常流水。</summary>
    /// <param name="query">Mapper 查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页行数，最大 200。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>分页行和总数。</returns>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按管理中心筛选并按差额金额倒序分页查询异常流水。</summary>
    /// <param name="query">包含 OrgId 及其他筛选项的查询条件。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页行数，最大 200。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>分页行和总数。</returns>
    Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryOrganizationPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>按主键读取异常流水。</summary>
    /// <param name="id">异常流水 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>记录或 null。</returns>
    Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>检测同车牌时间区间重叠并新增或更新异常流水。</summary>
    /// <param name="item">异常流水实体。</param>
    /// <param name="userId">操作者 ID。</param>
    /// <param name="epsId">管理中心 ID。</param>
    /// <param name="tenantId">租户 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>保存状态和流水 ID。</returns>
    Task<CarExceptRecordSaveResult> SaveAsync(CarExceptRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default);

    /// <summary>按车牌统计未软删除的异常流水条数和金额。</summary>
    /// <param name="carNo">精确车牌号。</param>
    /// <param name="status">可选状态筛选。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>统计结果；没有匹配记录时返回 null。</returns>
    Task<CarExceptRecord?> CountByPlateAsync(string carNo, string? status = null, CancellationToken cancellationToken = default);

    /// <summary>读取异常流水所属的有效补缴单 ID。</summary>
    /// <param name="id">异常流水 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>补缴单 ID；未关联时返回 -1。</returns>
    Task<string> GetConfirmIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>批量软删除异常流水；已有补缴关联时拒绝删除。</summary>
    /// <param name="ids">流水 ID 列表，最多 200 条。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>删除状态与影响行数。</returns>
    Task<CarExceptRecordDeleteResult> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default);

    /// <summary>按车辆 ID 物理删除相关异常流水，供车辆档案清理流程使用。</summary>
    /// <param name="carId">车辆档案 ID。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>受影响记录数。</returns>
    Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default);

    /// <summary>批量更新异常流水补缴状态。</summary>
    /// <param name="ids">流水 ID 列表，最多 500 条。</param>
    /// <param name="status">目标状态编码。</param>
    /// <param name="cancellationToken">操作取消信号。</param>
    /// <returns>受影响记录数。</returns>
    Task<int> UpdateStatusAsync(IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default);
}