/*
 * @description 定义后台业务库 sys_notice 的参数化读写访问端口。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>通知公告数据仓储。</summary>
public interface ISysNoticeRepository
{
    /// <summary>按 Java Mapper 筛选规则分页读取公告列表。</summary>
    Task<(IReadOnlyList<SysNotice> Rows, long Total)> QueryAsync(
        SysNoticeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按主键读取公告详情，不附加租户过滤，与 Java 详情路由一致。</summary>
    Task<SysNotice?> FindByIdAsync(long noticeId, CancellationToken cancellationToken = default);
    /// <summary>新增通知公告并返回自增主键。</summary>
    Task<long> InsertAsync(SysNotice notice, CancellationToken cancellationToken = default);
    /// <summary>按非空字段更新公告内容。</summary>
    Task<bool> UpdateAsync(SysNotice notice, CancellationToken cancellationToken = default);
    /// <summary>批量物理删除公告。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> noticeIds, CancellationToken cancellationToken = default);
}
