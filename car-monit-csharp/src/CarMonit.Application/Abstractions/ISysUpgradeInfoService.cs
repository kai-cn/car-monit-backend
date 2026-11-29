/*
 * @description 定义 Java ISysUpgradeInfoService 的系统升级记录维护业务用例。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统升级记录服务。</summary>
public interface ISysUpgradeInfoService
{
    /// <summary>分页查询当前租户有效升级记录。</summary>
    Task<(IReadOnlyList<SysUpgradeInfo> Rows, long Total)> QueryAsync(
        SysUpgradeInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取最新更新日志；语义对应 Java mapper 的 back_col1=1 全局标记。</summary>
    Task<SysUpgradeInfo?> FindNewestAsync(CancellationToken cancellationToken = default);
    /// <summary>读取当前租户的一条记录。</summary>
    Task<SysUpgradeInfo?> FindByIdAsync(string id, long tenantId, CancellationToken cancellationToken = default);
    /// <summary>按 Java save 语义新增或更新，创建者、租户和单位信息由会话覆盖。</summary>
    Task<bool> SaveAsync(SysUpgradeInfo item, long userId, long? epsId, long tenantId,
        CancellationToken cancellationToken = default);
    /// <summary>软删除当前租户的升级记录。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, long tenantId, CancellationToken cancellationToken = default);
}
