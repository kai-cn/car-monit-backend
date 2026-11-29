/*
 * @description 定义 Java ISysNoticeService 的公告管理与业务消息去重用例。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>通知公告业务服务。</summary>
public interface ISysNoticeService
{
    /// <summary>分页查询公告列表。</summary>
    Task<(IReadOnlyList<SysNotice> Rows, long Total)> QueryAsync(
        SysNoticeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取公告详情；匿名查看接口也复用此只读方法。</summary>
    Task<SysNotice?> FindByIdAsync(long noticeId, CancellationToken cancellationToken = default);
    /// <summary>新增公告；公告类型、创建用户和租户来自 Java 服务端行为。</summary>
    Task<long> CreateAsync(SysNotice notice, string currentUserId, long? tenantId, CancellationToken cancellationToken = default);
    /// <summary>修改公告，并由认证主体设置更新人。</summary>
    Task<bool> UpdateAsync(SysNotice notice, string currentUserId, CancellationToken cancellationToken = default);
    /// <summary>批量删除公告。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> noticeIds, CancellationToken cancellationToken = default);
    /// <summary>按 Java 到货时间异常通知规则，内容相同则返回既有公告 ID。</summary>
    Task<long> AddDeliveryTimeAbnormalAsync(
        SysNotice notice, string currentUserId, long? tenantId, CancellationToken cancellationToken = default);
}
