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
    public async Task<long> CreateAsync(
        SysUserMutation user, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ValidateUser(user, requireUserName: true);
        if (!RuoYiUserPasswordPolicy.IsValid(user.Password))
            throw new ArgumentException("对不起，密码长度8-20位且至少包含大写字母、小写字母、数字和特殊符号。", nameof(user.Password));

        var hash = BCrypt.Net.BCrypt.HashPassword(user.Password, workFactor: 10);
        return await repository.InsertAsync(user, hash, actor, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(
        SysUserMutation user, string? actor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.UserId is not > 0)
            throw new ArgumentException("修改用户必须提供有效 userId。", nameof(user.UserId));
        EnsureMutable(user.UserId.Value);
        if (!string.IsNullOrEmpty(user.Password))
            throw new ArgumentException("普通资料编辑不能修改密码，请使用 resetPwd 接口。", nameof(user.Password));
        ValidateUser(user, requireUserName: false);
        return await repository.UpdateAsync(user, actor, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<long> userIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        var ids = userIds.Where(id => id > 0).Distinct().ToArray();
        EnsureMutable(ids);
        return await repository.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> ChangeStatusAsync(
        long userId, string status, string? actor, CancellationToken cancellationToken = default)
    {
        EnsureMutable(userId);
        if (status is not ("0" or "1"))
            throw new ArgumentException("用户状态只允许 0 或 1。", nameof(status));
        return await repository.ChangeStatusAsync(userId, status, actor, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> ResetPasswordAsync(
        long userId, string password, string? actor, CancellationToken cancellationToken = default)
    {
        EnsureMutable(userId);
        if (!RuoYiUserPasswordPolicy.IsValid(password))
            throw new ArgumentException("对不起，密码长度8-20位且至少包含大写字母、小写字母、数字和特殊符号。", nameof(password));
        var hash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 10);
        return await repository.ResetPasswordAsync(userId, hash, actor, cancellationToken).ConfigureAwait(false);
    }

    private static void EnsureMutable(long userId)
    {
        if (userId == 1)
            throw new SysUserForbiddenException("不允许操作超级管理员用户。");
        if (userId <= 0)
            throw new ArgumentException("用户 ID 必须为正数。", nameof(userId));
    }

    private static void EnsureMutable(IEnumerable<long> userIds)
    {
        if (userIds.Contains(1L))
            throw new SysUserForbiddenException("不允许操作超级管理员用户。");
    }

    private static void ValidateUser(SysUserMutation user, bool requireUserName)
    {
        if (requireUserName && string.IsNullOrWhiteSpace(user.UserName))
            throw new ArgumentException("用户账号不能为空。", nameof(user.UserName));
        if (user.UserName is { Length: > 50 })
            throw new ArgumentException("用户账号长度不能超过50个字符。", nameof(user.UserName));
        if (user.NickName is { Length: > 50 })
            throw new ArgumentException("用户昵称长度不能超过50个字符。", nameof(user.NickName));
        if (user.Email is { Length: > 50 })
            throw new ArgumentException("邮箱长度不能超过50个字符。", nameof(user.Email));
        if (user.Phonenumber is { Length: > 50 })
            throw new ArgumentException("手机号码长度不能超过50个字符。", nameof(user.Phonenumber));
        if (user.RoleIds?.Any(id => id <= 0) == true || user.PostIds?.Any(id => id <= 0) == true)
            throw new ArgumentException("角色和岗位关联 ID 只能包含正数。");
        if (user.Status is not null && user.Status is not ("0" or "1"))
            throw new ArgumentException("用户状态只允许 0 或 1。", nameof(user.Status));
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

/// <summary>试图修改或删除超级管理员用户。</summary>
/// <param name="message">拒绝操作原因。</param>
public sealed class SysUserForbiddenException(string message) : Exception(message);

/// <summary>用户名、手机号或邮箱与其他有效用户冲突。</summary>
/// <param name="message">与 Java Controller 业务提示对应的冲突信息。</param>
public sealed class SysUserConflictException(string message) : Exception(message);
