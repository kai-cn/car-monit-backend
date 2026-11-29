/*
 * @description 实现 Java SysUserService.selectUserList 的分页查询用例。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统用户管理服务。</summary>
/// <param name="repository">MySQL 用户列表仓储。</param>
public sealed class SysUserService(ISysUserRepository repository) : ISysUserService
{
    /// <inheritdoc/>
    public async Task<SysUser?> FindByIdAsync(
        long userId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default)
    {
        var page = await repository.QueryAsync(
            new SysUserQuery { UserId = userId }, dataScope, 1, 1, cancellationToken).ConfigureAwait(false);
        return page.Rows.FirstOrDefault();
    }

    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysUser> Rows, long Total)> QueryAsync(
        SysUserQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dataScope);
        return repository.QueryAsync(query, dataScope, Math.Max(1, pageNum),
            Math.Clamp(pageSize, 1, 200), cancellationToken);
    }
}
