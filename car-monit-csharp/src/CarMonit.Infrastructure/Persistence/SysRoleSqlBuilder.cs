/*
 * @description 构造 Java SysRoleMapper.selectRoleList 的参数化筛选及 @DataScope(deptAlias=d) 条件。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>角色列表查询 SQL 条件和参数集合。</summary>
/// <param name="WhereClause">以 WHERE 开始的可信 SQL 条件。</param>
/// <param name="Parameters">绑定到 DbCommand 的参数。</param>
public sealed record SysRoleSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>将角色筛选与当前用户部门数据范围组合。</summary>
public static class SysRoleSqlBuilder
{
    /// <summary>生成角色列表查询 WHERE 子句。</summary>
    /// <param name="query">角色筛选条件。</param>
    /// <param name="dataScope">由用户角色 dataScope 计算的参数化 SQL 范围。</param>
    /// <returns>安全、参数化的角色筛选条件。</returns>
    public static SysRoleSqlParts Build(SysRoleQuery query, RuoYiDataScopeFilter dataScope)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dataScope);
        var clauses = new List<string> { "r.del_flag = '0'" };
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(query.RoleName))
        {
            clauses.Add("r.role_name LIKE CONCAT('%', @roleName, '%')");
            parameters["@roleName"] = query.RoleName.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            clauses.Add("r.status = @status");
            parameters["@status"] = query.Status.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.RoleKey))
        {
            clauses.Add("r.role_key = @roleKey");
            parameters["@roleKey"] = query.RoleKey.Trim();
        }
        if (query.RoleId.HasValue)
        {
            clauses.Add("r.role_id = @roleId");
            parameters["@roleId"] = query.RoleId.Value;
        }
        if (query.BeginTime.HasValue)
        {
            clauses.Add("DATE(r.create_time) >= @beginTime");
            parameters["@beginTime"] = query.BeginTime.Value.Date;
        }
        if (query.EndTime.HasValue)
        {
            clauses.Add("DATE(r.create_time) <= @endTime");
            parameters["@endTime"] = query.EndTime.Value.Date;
        }

        if (!string.IsNullOrWhiteSpace(dataScope.SqlFragment))
        {
            var fragment = dataScope.SqlFragment.Trim();
            if (fragment.StartsWith("AND ", StringComparison.OrdinalIgnoreCase))
                fragment = fragment[4..].TrimStart();
            clauses.Add(fragment);
            foreach (var (key, value) in dataScope.Parameters)
            {
                if (!parameters.TryAdd(key, value))
                    throw new InvalidOperationException($"角色数据范围参数冲突：{key}");
            }
        }

        return new SysRoleSqlParts("WHERE " + string.Join(" AND ", clauses), parameters);
    }
}
