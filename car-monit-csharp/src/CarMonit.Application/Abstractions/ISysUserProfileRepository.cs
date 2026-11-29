/*
 * @description 定义个人资料字段、岗位组及密码的独立持久化访问端口。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>个人资料数据访问；不触碰用户角色/岗位关联和部门归属。</summary>
public interface ISysUserProfileRepository
{
    /// <summary>按用户主键读取当前岗位名称。</summary>
    Task<IReadOnlyList<string>> FindPostNamesAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>更新个人资料允许修改的字段，并在事务内校验手机号/邮箱唯一性。</summary>
    /// <param name="userId">来自 JWT/Redis LoginUser 的当前用户 ID。</param>
    /// <param name="update">昵称、邮箱、手机号和性别；不含可变用户 ID、租户和权限。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>当前用户存在且更新执行完成时 true。</returns>
    /// <exception cref="SysUserProfileConflictException">手机号或邮箱已被其他有效用户占用。</exception>
    Task<bool> UpdateProfileAsync(long userId, SysUserProfileUpdate update,
        CancellationToken cancellationToken = default);

    /// <summary>更新当前用户的 BCrypt 密码散列并刷新数据库更新时间。</summary>
    Task<bool> UpdatePasswordAsync(long userId, string userName, string passwordHash,
        CancellationToken cancellationToken = default);
}

/// <summary>个人资料手机号或邮箱与其他有效账户冲突。</summary>
/// <param name="message">可返回给用户的业务错误消息，不包含密码或散列。</param>
public sealed class SysUserProfileConflictException(string message) : Exception(message);
