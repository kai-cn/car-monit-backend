/*
 * @description 定义 sys_upgrade_info 列表、最新记录、租户记录和软删除数据访问端口。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统升级记录持久化仓储。</summary>
public interface ISysUpgradeInfoRepository
{
    /// <summary>按 Java Mapper 条件和当前租户分页读取有效升级记录。</summary>
    Task<(IReadOnlyList<SysUpgradeInfo> Rows, long Total)> QueryAsync(
        SysUpgradeInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取当前租户的最新标记有效记录；按 Java Mapper 全局 update_time 倒序选择。</summary>
    Task<SysUpgradeInfo?> FindNewestAsync(CancellationToken cancellationToken = default);
    /// <summary>按 UUID 和租户读取升级记录，避免跨租户读取。</summary>
    Task<SysUpgradeInfo?> FindByIdAsync(string id, long tenantId, CancellationToken cancellationToken = default);
    /// <summary>新增记录并返回 UUID。</summary>
    Task<string> InsertAsync(SysUpgradeInfo item, long userId, long? epsId, long tenantId,
        CancellationToken cancellationToken = default);
    /// <summary>更新当前租户已有记录的版本、说明和标记字段。</summary>
    Task<bool> UpdateAsync(SysUpgradeInfo item, long userId, long tenantId,
        CancellationToken cancellationToken = default);
    /// <summary>按租户软删除指定 UUID 集合。</summary>
    Task<int> DeleteAsync(IReadOnlyList<string> ids, long tenantId, CancellationToken cancellationToken = default);
}
