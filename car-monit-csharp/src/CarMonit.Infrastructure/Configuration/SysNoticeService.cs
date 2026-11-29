/*
 * @description 实现 Java SysNoticeServiceImpl 的通知维护、会话租户写入和业务通知去重。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>通知公告服务。</summary>
/// <param name="repository">后台 MySQL sys_notice 仓储。</param>
public sealed class SysNoticeService(ISysNoticeRepository repository) : ISysNoticeService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysNotice> Rows, long Total)> QueryAsync(
        SysNoticeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<SysNotice?> FindByIdAsync(long noticeId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(noticeId, cancellationToken);

    /// <inheritdoc/>
    public Task<long> CreateAsync(
        SysNotice notice, string currentUserId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new ArgumentException("当前登录主体缺少 userId。", nameof(currentUserId));
        // Java ServiceImpl 会覆盖 Controller 设置的 createBy，并强制通知类型为 1。
        notice.NoticeType = "1";
        notice.CreateBy = currentUserId;
        notice.TenantId = tenantId;
        return repository.InsertAsync(notice, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> UpdateAsync(
        SysNotice notice, string currentUserId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (notice.NoticeId is not > 0) throw new ArgumentException("修改公告必须提供 noticeId。", nameof(notice));
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new ArgumentException("当前登录主体缺少 userId。", nameof(currentUserId));
        notice.UpdateBy = currentUserId;
        return repository.UpdateAsync(notice, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<int> DeleteAsync(IReadOnlyList<long> noticeIds, CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(noticeIds, cancellationToken);

    /// <inheritdoc/>
    public async Task<long> AddDeliveryTimeAbnormalAsync(
        SysNotice notice, string currentUserId, long? tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        var existing = await repository.QueryAsync(
            new SysNoticeQuery
            {
                NoticeTitle = notice.NoticeTitle,
                NoticeType = notice.NoticeType,
                CreateBy = notice.CreateBy,
                Status = notice.Status,
                BussId = notice.BussId,
                BussName = notice.BussName,
                TenantId = notice.TenantId,
                NoticeContent = notice.NoticeContent
            }, 1, 1, cancellationToken).ConfigureAwait(false);
        var existingNoticeId = existing.Rows.FirstOrDefault()?.NoticeId;
        if (existingNoticeId.HasValue)
            return existingNoticeId.Value;

        notice.NoticeType = "1";
        notice.Status = "0";
        notice.CreateBy = currentUserId;
        notice.TenantId = tenantId;
        return await repository.InsertAsync(notice, cancellationToken).ConfigureAwait(false);
    }
}
