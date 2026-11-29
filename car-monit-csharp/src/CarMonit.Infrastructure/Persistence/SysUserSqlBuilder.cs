/*
 * @description 参数化移植 Java SysUserMapper.selectUserList 的筛选和 DataScope 条件。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>用户列表 WHERE 子句与数据库绑定参数。</summary>
/// <param name="WhereClause">包含有效记录条件和筛选条件的 WHERE SQL。</param>
/// <param name="Parameters">必须作为 DbParameter 绑定的值集合。</param>
public sealed record SysUserSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>生成与 Java SysUserMapper.selectUserList 一致的查询筛选规则。</summary>
public static class SysUserSqlBuilder
{
    /// <summary>构建用户筛选及 DataScope；不接受调用方提供 SQL 片段。</summary>
    /// <param name="query">来自 QueryString 的用户筛选条件。</param>
    /// <param name="dataScope">仅允许由认证服务生成的 DataScope 片段。</param>
    /// <returns>以 u.del_flag='0' 为基础的 WHERE 子句和安全参数。</returns>
    public static SysUserSqlParts BuildWhere(SysUserQuery query, RuoYiDataScopeFilter dataScope)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dataScope);
        var conditions = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);

        AddEqual(conditions, parameters, "u.user_id", "@userId", query.UserId);
        AddEqual(conditions, parameters, "u.user_no", "@userNo", query.UserNo);
        AddLike(conditions, parameters, "u.user_name", "@userName", query.UserName);
        AddEqual(conditions, parameters, "u.status", "@status", query.Status);
        AddLike(conditions, parameters, "u.phonenumber", "@phonenumber", query.Phonenumber);

        if (query.BeginTime.HasValue)
        {
            conditions.Add("DATE_FORMAT(u.create_time, '%y%m%d') >= DATE_FORMAT(@beginTime, '%y%m%d')");
            parameters.Add("@beginTime", query.BeginTime.Value);
        }
        if (query.EndTime.HasValue)
        {
            conditions.Add("DATE_FORMAT(u.create_time, '%y%m%d') <= DATE_FORMAT(@endTime, '%y%m%d')");
            parameters.Add("@endTime", query.EndTime.Value);
        }
        if (query.DeptId is > 0)
        {
            conditions.Add("(u.dept_id = @deptId OR u.dept_id IN " +
                "(SELECT t.dept_id FROM sys_dept t WHERE FIND_IN_SET(@deptId, t.ancestors)))");
            parameters.Add("@deptId", query.DeptId.Value);
        }

        AddEqual(conditions, parameters, "u.user_type", "@userType", query.UserType);
        AddEqual(conditions, parameters, "u.cert_entity_id", "@certEntityId", query.CertEntityId);
        AddEqual(conditions, parameters, "u.cert_id", "@certId", query.CertId);
        AddEqual(conditions, parameters, "u.buss_id", "@bussId", query.BussId);
        AddLike(conditions, parameters, "u.buss_name", "@bussName", query.BussName);
        AddLike(conditions, parameters, "u.eps_name", "@epsName", query.EpsName);
        if (query.TenantId.HasValue)
        {
            conditions.Add("d.tenant_id = @tenantId");
            parameters.Add("@tenantId", query.TenantId.Value);
        }
        if (!string.IsNullOrEmpty(query.RoleCode))
        {
            conditions.Add("""
                EXISTS (
                    SELECT 1
                    FROM sys_user_role t1
                    INNER JOIN sys_role t2 ON t2.role_id = t1.role_id
                    WHERE t2.del_flag = '0'
                      AND t1.user_id = u.user_id
                      AND t2.role_key = @roleCode
                )
                """);
            parameters.Add("@roleCode", query.RoleCode);
        }
        AddLike(conditions, parameters, "u.nick_name", "@queryNickName", query.QueryNickName);
        AddNotEqual(conditions, parameters, "u.user_id", "@excludeId", query.ExcludeId);

        var where = " WHERE u.del_flag = '0'";
        if (conditions.Count > 0)
            where += " AND (" + string.Join(" AND ", conditions) + ")";
        where += dataScope.SqlFragment;

        foreach (var pair in dataScope.Parameters)
        {
            if (!parameters.TryAdd(pair.Key, pair.Value))
                throw new InvalidOperationException($"DataScope 参数名冲突：{pair.Key}");
        }
        return new SysUserSqlParts(where, parameters);
    }

    private static void AddEqual(
        ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, object? value)
    {
        if (value is null || value is string text && text.Length == 0) return;
        conditions.Add($"{column} = {parameter}");
        parameters.Add(parameter, value);
    }

    private static void AddLike(
        ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} LIKE CONCAT('%', {parameter}, '%')");
        parameters.Add(parameter, value);
    }

    private static void AddNotEqual(
        ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, long? value)
    {
        if (!value.HasValue) return;
        conditions.Add($"{column} <> {parameter}");
        parameters.Add(parameter, value.Value);
    }
}
