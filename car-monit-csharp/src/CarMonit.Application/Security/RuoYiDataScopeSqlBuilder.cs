/*
 * @description 参数化移植 Java DataScopeAspect 的 1-5 级数据权限范围计算规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Text.RegularExpressions;

namespace CarMonit.Application.Security;

/// <summary>将 LoginUser.user.roles[].dataScope 转换为 MySQL 安全过滤条件。</summary>
public static partial class RuoYiDataScopeSqlBuilder
{
    private static readonly Regex AliasPattern = new("^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>根据角色权限并集构造参数化 SQL；dataScope=1 优先解除全部过滤。</summary>
    /// <param name="roles">当前用户已加载角色集合。</param>
    /// <param name="userId">当前用户主键。</param>
    /// <param name="departmentId">当前用户部门主键。</param>
    /// <param name="departmentAlias">注解 deptAlias，必须是可信 SQL 标识符。</param>
    /// <param name="userAlias">注解 userAlias，必须是可信 SQL 标识符；self scope 可为空。</param>
    /// <returns>仅包含动态参数的 SQL 条件；管理员调用方应绕过本 builder。</returns>
    public static RuoYiDataScopeFilter Build(
        IEnumerable<RuoYiLoginRoleRecord> roles,
        string userId,
        string? departmentId,
        string departmentAlias,
        string? userAlias)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(departmentAlias);
        if (!string.IsNullOrWhiteSpace(departmentAlias) && !AliasPattern.IsMatch(departmentAlias))
            throw new ArgumentException("deptAlias 必须是可信 SQL 标识符。", nameof(departmentAlias));
        if (!string.IsNullOrWhiteSpace(userAlias) && !AliasPattern.IsMatch(userAlias))
            throw new ArgumentException("userAlias 必须是可信 SQL 标识符。", nameof(userAlias));

        var fragments = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var index = 0;

        foreach (var role in roles)
        {
            switch (role.DataScope)
            {
                case "1":
                    // Java 遇到任意全量角色就清除之前拼接的 OR 条件。
                    return new RuoYiDataScopeFilter("", new Dictionary<string, object>());

                case "2":
                    RequireDepartmentAlias(departmentAlias);
                    var roleParameter = $"@dsRoleId{index++}";
                    fragments.Add($"{departmentAlias}.dept_id IN (SELECT dept_id FROM sys_role_dept WHERE role_id = {roleParameter})");
                    parameters[roleParameter] = role.RoleId;
                    break;

                case "3":
                    RequireDepartmentAlias(departmentAlias);
                    var exactDepartment = $"@dsDeptId{index++}";
                    fragments.Add($"{departmentAlias}.dept_id = {exactDepartment}");
                    parameters[exactDepartment] = RequireDepartmentId(departmentId);
                    break;

                case "4":
                    RequireDepartmentAlias(departmentAlias);
                    var childDepartment = $"@dsChildDeptId{index++}";
                    fragments.Add($"{departmentAlias}.dept_id IN (SELECT dept_id FROM sys_dept WHERE dept_id = {childDepartment} OR FIND_IN_SET({childDepartment}, ancestors))");
                    parameters[childDepartment] = RequireDepartmentId(departmentId);
                    break;

                case "5":
                    if (string.IsNullOrWhiteSpace(userAlias))
                    {
                        // Java 注解没有 userAlias 时显式 OR 1=0，避免本人范围意外放宽。
                        fragments.Add("1=0");
                    }
                    else
                    {
                        var selfUser = $"@dsUserId{index++}";
                        fragments.Add($"{userAlias}.user_id = {selfUser}");
                        parameters[selfUser] = userId;
                    }
                    break;
            }
        }

        return fragments.Count == 0
            ? new RuoYiDataScopeFilter("", parameters)
            : new RuoYiDataScopeFilter(" AND (" + string.Join(" OR ", fragments) + ")", parameters);
    }

    private static void RequireDepartmentAlias(string alias)
    {
        if (!AliasPattern.IsMatch(alias))
            throw new ArgumentException("deptAlias 必须是可信 SQL 标识符。", nameof(alias));
    }

    private static string RequireDepartmentId(string? departmentId) =>
        !string.IsNullOrWhiteSpace(departmentId)
            ? departmentId
            : throw new ArgumentException("当前用户缺少 deptId，不能应用部门数据权限。", nameof(departmentId));
}
