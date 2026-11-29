/*
 * @description 迁移 Java SysUpgradeInfoServiceImpl 的服务端身份覆盖、记录维护和软删除规则。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统升级信息服务。</summary>
public sealed class SysUpgradeInfoService(ISysUpgradeInfoRepository repository) : ISysUpgradeInfoService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysUpgradeInfo> Rows, long Total)> QueryAsync(
        SysUpgradeInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 10_000), cancellationToken);

    /// <inheritdoc/>
    public Task<SysUpgradeInfo?> FindNewestAsync(CancellationToken cancellationToken = default) =>
        repository.FindNewestAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<SysUpgradeInfo?> FindByIdAsync(string id, long tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        EnsureTenant(tenantId);
        return repository.FindByIdAsync(id, tenantId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> SaveAsync(SysUpgradeInfo item, long userId, long? epsId, long tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new UnauthorizedAccessException("登录会话缺少有效 userId。");
        EnsureTenant(tenantId);
        if (string.IsNullOrWhiteSpace(item.Id))
        {
            item.Id = await repository.InsertAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
            return true;
        }
        return await repository.UpdateAsync(item, userId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<int> DeleteAsync(IReadOnlyList<string> ids, long tenantId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        EnsureTenant(tenantId);
        return repository.DeleteAsync(ids, tenantId, cancellationToken);
    }

    private static void EnsureTenant(long tenantId)
    {
        if (tenantId <= 0) throw new UnauthorizedAccessException("登录会话缺少有效 tenantId。");
    }
}
