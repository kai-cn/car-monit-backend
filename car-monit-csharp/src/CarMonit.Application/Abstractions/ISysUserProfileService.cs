/*
 * @description 定义登录用户个人资料读取、资料编辑和自行改密用例。
 * @author GPT-6
 * @date 2026-11-29 22:55:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Application.Abstractions;

/// <summary>个人资料业务服务；用户身份和会话 UUID 均由认证中间件提供。</summary>
public interface ISysUserProfileService
{
    /// <summary>读取当前用户脱敏资料、角色组及岗位组。</summary>
    Task<(IReadOnlyDictionary<string, object?> User, string RoleGroup, string PostGroup)?> GetAsync(
        string userId, string userName, CancellationToken cancellationToken = default);

    /// <summary>更新当前用户资料并 compare-and-set 刷新当前 Redis LoginUser。</summary>
    Task<bool> UpdateAsync(string userId, string userName, string sessionUuid,
        SysUserProfileUpdate update, CancellationToken cancellationToken = default);

    /// <summary>验证旧密码、应用 Java 密码强度规则、保存 BCrypt 并刷新当前 Redis LoginUser。</summary>
    Task<bool> UpdatePasswordAsync(string userId, string userName, string sessionUuid,
        SysUserProfilePasswordChange change, CancellationToken cancellationToken = default);
}
