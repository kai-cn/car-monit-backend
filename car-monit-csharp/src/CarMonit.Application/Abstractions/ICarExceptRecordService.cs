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
}