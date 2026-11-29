/*
 * @description 构建 SysDeptMapper.selectDeptList 的参数化筛选 SQL，动态列仅使用固定白名单。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>部门列表查询的 SQL 构建结果。</summary>
/// <param name="WhereClause">WHERE 起始的可信 SQL 条件。</param>
/// <param name="Parameters">查询值，所有用户输入均通过参数传递。</param>
public sealed record SysDeptSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>将部门筛选条件与 RuoYi dataScope 条件合并成参数化 SQL。</summary>
public static class SysDeptSqlBuilder
{
    /// <summary>生成部门查询 WHERE 子句。</summary>
    /// <param name="query">来自请求查询字符串的字段。</param>
    /// <param name="dataScope">从 Redis LoginUser 角色数据范围计算的 SQL 片段。</param>
    /// <returns>固定字段白名单、参数化取值的查询条件。</returns>
    public static SysDeptSqlParts Build(SysDeptQuery query, RuoYiDataScopeFilter dataScope)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dataScope);
        var clauses = new List<string> { "d.del_flag = '0'" };
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);

        AddExact(clauses, parameters, "d.dept_id", "deptId", query.DeptId);
        AddExact(clauses, parameters, "d.parent_id", "parentId", query.ParentId);
        AddLike(clauses, parameters, "d.dept_name", "deptName", query.DeptName);
        AddExact(clauses, parameters, "d.status", "status", query.Status);
        AddExact(clauses, parameters, "d.is_zbzg", "isZbzg", query.IsZbzg);
        AddExact(clauses, parameters, "d.is_uint", "isUint", query.IsUint);
        AddExact(clauses, parameters, "d.tree_leavel", "treeLeavel", query.TreeLeavel);
        AddExact(clauses, parameters, "d.sub_code", "subCode", query.SubCode);
        AddExact(clauses, parameters, "d.dept_jc", "deptJc", query.DeptJc);
        AddExact(clauses, parameters, "d.tenant_id", "tenantId", query.TenantId);
        AddExact(clauses, parameters, "d.leader_id", "leaderId", query.LeaderId);
        AddExact(clauses, parameters, "d.leader", "leader", query.Leader);
        AddExact(clauses, parameters, "d.fgld_id", "fgldId", query.FgldId);
        AddLike(clauses, parameters, "d.fgld_name", "fgldName", query.FgldName);

        if (!string.IsNullOrWhiteSpace(query.DeptSubCode))
        {
            clauses.Add("d.sub_code LIKE CONCAT(@deptSubCode, '%')");
            parameters["@deptSubCode"] = query.DeptSubCode.Trim();
        }

        if (string.Equals(query.Flag, "sjzbDept", StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(query.DataId))
        {
            clauses.Add("""
                EXISTS (
                    SELECT 1
                    FROM sys_dept scope_unit
                    INNER JOIN sys_dept scope_parent ON scope_parent.dept_id = scope_unit.parent_id
                    WHERE scope_unit.del_flag = '0'
                      AND scope_parent.del_flag = '0'
                      AND scope_unit.dept_id = @dataId
                      AND scope_parent.dept_id = d.tenant_id
                )
                """);
            parameters["@dataId"] = query.DataId.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dataScope.SqlFragment))
        {
            var scopeClause = dataScope.SqlFragment.Trim();
            if (scopeClause.StartsWith("AND ", StringComparison.OrdinalIgnoreCase))
            {
                scopeClause = scopeClause[4..].TrimStart();
            }
            clauses.Add(scopeClause);
            foreach (var (key, value) in dataScope.Parameters)
            {
                if (parameters.ContainsKey(key))
                    throw new InvalidOperationException($"部门 SQL 数据范围参数名冲突：{key}");
                parameters.Add(key, value);
            }
        }

        return new SysDeptSqlParts("WHERE " + string.Join(" AND ", clauses), parameters);
    }

    private static void AddExact<T>(
        ICollection<string> clauses,
        IDictionary<string, object> parameters,
        string column,
        string name,
        T? value) where T : struct
    {
        if (!value.HasValue) return;
        clauses.Add(column + " = @" + name);
        parameters["@" + name] = value.Value;
    }

    private static void AddExact(
        ICollection<string> clauses,
        IDictionary<string, object> parameters,
        string column,
        string name,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        clauses.Add(column + " = @" + name);
        parameters["@" + name] = value.Trim();
    }

    private static void AddLike(
        ICollection<string> clauses,
        IDictionary<string, object> parameters,
        string column,
        string name,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        clauses.Add(column + " LIKE CONCAT('%', @" + name + ", '%')");
        parameters["@" + name] = value.Trim();
    }
}
