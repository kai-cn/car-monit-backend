/*
 * @description 迁移 Java SysProfileController 的个人资料、旧密码校验和 Redis LoginUser 刷新行为。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>登录用户个人资料服务；更新后刷新 Redis Fastjson LoginUser 会话。</summary>
/// <param name="users">读取当前登录用户、BCrypt 密码和角色权限的仓储。</param>
/// <param name="profiles">独立的个人资料 MySQL 仓储。</param>
/// <param name="sessionRefresher">以 Redis compare-and-set 更新原始登录会话。</param>
/// <param name="logger">只记录会话刷新状态，不记录个人资料或密码。</param>
public sealed class SysUserProfileService(
    IRuoYiLoginUserRepository users,
    ISysUserProfileRepository profiles,
    IRuoYiLoginSessionRefresher sessionRefresher,
    ILogger<SysUserProfileService> logger) : ISysUserProfileService
{
    /// <inheritdoc/>
    public async Task<(IReadOnlyDictionary<string, object?> User, string RoleGroup, string PostGroup)?> GetAsync(
        string userId, string userName, CancellationToken cancellationToken = default)
    {
        var account = await FindCurrentUserAsync(userId, userName, cancellationToken).ConfigureAwait(false);
        if (account is null) return null;

        var user = new Dictionary<string, object?>(account.UserProperties, StringComparer.Ordinal);
        // Java SysUser.password 是认证资料；个人资料响应不应向浏览器暴露 BCrypt 散列。
        user.Remove("password");
        var roleGroup = string.Join(",", account.Roles
            .Select(role => role.RoleName)
            .Where(name => !string.IsNullOrEmpty(name)));
        var postNames = await profiles.FindPostNamesAsync(
            long.Parse(account.UserId, System.Globalization.CultureInfo.InvariantCulture), cancellationToken)
            .ConfigureAwait(false);
        return (user, roleGroup, string.Join(",", postNames));
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(
        string userId, string userName, string sessionUuid,
        SysUserProfileUpdate update, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        var account = await FindCurrentUserAsync(userId, userName, cancellationToken).ConfigureAwait(false);
        if (account is null) return false;
        ValidateProfile(update);

        var id = long.Parse(account.UserId, System.Globalization.CultureInfo.InvariantCulture);
        var updated = await profiles.UpdateProfileAsync(id, update, cancellationToken).ConfigureAwait(false);
        if (!updated) return false;
        await RefreshSessionAsync(sessionUuid, userId, userName, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdatePasswordAsync(
        string userId, string userName, string sessionUuid,
        SysUserProfilePasswordChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        var account = await FindCurrentUserAsync(userId, userName, cancellationToken).ConfigureAwait(false);
        if (account is null) return false;

        if (string.IsNullOrEmpty(change.OldPassword) ||
            !VerifyPassword(change.OldPassword, account.PasswordHash))
            throw new SysUserProfilePasswordException("修改密码失败，旧密码错误。");
        if (string.IsNullOrEmpty(change.NewPassword) ||
            VerifyPassword(change.NewPassword, account.PasswordHash))
            throw new SysUserProfilePasswordException("新密码不能与旧密码相同。");
        if (!RuoYiUserPasswordPolicy.IsValid(change.NewPassword))
            throw new SysUserProfilePasswordException(
                "对不起，密码长度8-20位且至少包含大写字母、小写字母、数字和特殊符号！");

        var hash = BCrypt.Net.BCrypt.HashPassword(change.NewPassword, workFactor: 10);
        var id = long.Parse(account.UserId, System.Globalization.CultureInfo.InvariantCulture);
        var updated = await profiles.UpdatePasswordAsync(id, account.UserName, hash, cancellationToken)
            .ConfigureAwait(false);
        if (!updated) return false;
        await RefreshSessionAsync(sessionUuid, userId, userName, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<CarMonit.Application.Security.RuoYiLoginUserRecord?> FindCurrentUserAsync(
        string userId, string userName, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        var account = await users.FindByUserNameAsync(userName, cancellationToken).ConfigureAwait(false);
        if (account is null || !string.Equals(account.UserId, userId, StringComparison.Ordinal) ||
            account.Status != "0" || account.DeleteFlag != "0")
            return null;
        return account;
    }

    private async Task RefreshSessionAsync(
        string sessionUuid, string userId, string userName, CancellationToken cancellationToken)
    {
        var refreshed = await sessionRefresher.RefreshCurrentSessionAsync(
            sessionUuid, userId, userName, cancellationToken).ConfigureAwait(false);
        if (!refreshed)
        {
            // NOTE: MySQL 已提交；Redis 刷新失败不能伪装成数据库回滚，需让运维按会话 UUID 排查。
            logger.LogError(
                "个人资料已提交，但当前 LoginUser 会话未能刷新；UserId={UserId}, Session={SessionUuid}",
                userId, sessionUuid);
        }
    }

    private static bool VerifyPassword(string password, string hash)
    {
        try { return BCrypt.Net.BCrypt.Verify(password, hash); }
        catch (Exception exception) when (exception is ArgumentException ||
                                           exception.GetType().Name == "SaltParseException")
        {
            return false;
        }
    }

    private static void ValidateProfile(SysUserProfileUpdate update)
    {
        if (update.NickName is { Length: > 30 })
            throw new ArgumentException("用户昵称长度不能超过30个字符。", nameof(update.NickName));
        if (update.Phonenumber is { Length: > 11 })
            throw new ArgumentException("手机号码长度不能超过11个字符。", nameof(update.Phonenumber));
        if (update.Email is { Length: > 50 })
            throw new ArgumentException("邮箱长度不能超过50个字符。", nameof(update.Email));
        if (!string.IsNullOrEmpty(update.Email) &&
            !System.Net.Mail.MailAddress.TryCreate(update.Email, out _))
            throw new ArgumentException("邮箱格式不正确。", nameof(update.Email));
    }
}

/// <summary>用户个人资料或旧密码校验未通过。</summary>
/// <param name="message">可返回的业务错误；不包含密码或密码散列。</param>
public sealed class SysUserProfilePasswordException(string message) : Exception(message);
