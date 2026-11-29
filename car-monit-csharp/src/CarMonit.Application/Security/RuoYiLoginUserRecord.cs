/*
 * @description 表示从 RuoYi sys_user、sys_role 与 sys_menu 读取的登录身份数据。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Security;

/// <summary>登录验证所需的用户、角色、菜单权限和兼容 SysUser JSON 属性。</summary>
/// <param name="UserId">RuoYi 用户主键。</param>
/// <param name="UserName">登录名。</param>
/// <param name="PasswordHash">BCrypt 编码密码，仅用于验证，不得返回 API。</param>
/// <param name="Status">sys_user.status。</param>
/// <param name="DeleteFlag">sys_user.del_flag。</param>
/// <param name="Roles">有效角色集合。</param>
/// <param name="Permissions">有效菜单权限集合。</param>
/// <param name="UserProperties">序列化进 LoginUser.user 的 Java SysUser camelCase 属性。</param>
public sealed record RuoYiLoginUserRecord(
    string UserId,
    string UserName,
    string PasswordHash,
    string Status,
    string DeleteFlag,
    IReadOnlyList<RuoYiLoginRoleRecord> Roles,
    IReadOnlySet<string> Permissions,
    IReadOnlyDictionary<string, object?> UserProperties);

/// <summary>登录用户被授予的有效角色信息。</summary>
/// <param name="RoleId">角色主键。</param>
/// <param name="RoleName">角色显示名称。</param>
/// <param name="RoleKey">角色权限标识。</param>
/// <param name="RoleSort">角色排序值。</param>
/// <param name="DataScope">RuoYi 数据权限范围编码。</param>
/// <param name="Status">sys_role.status；Java 角色列表会保留停用角色。</param>
/// <param name="DeleteFlag">sys_role.del_flag；仅逻辑删除角色不纳入列表。</param>
public sealed record RuoYiLoginRoleRecord(
    string RoleId, string RoleName, string RoleKey, string RoleSort, string DataScope, string Status, string DeleteFlag);
