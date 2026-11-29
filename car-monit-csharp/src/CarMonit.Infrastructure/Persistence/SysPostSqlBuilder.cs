/*
 * @description 将 Java SysPostMapper 的动态筛选条件转换为参数化 MySQL SQL。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>岗位列表动态 SQL 及绑定参数集合。</summary>
/// <param name="WhereClause">以 WHERE 开始的条件；无筛选时为空。</param>
/// <param name="Parameters">必须通过 DbParameter 绑定的值。</param>
public sealed record SysPostSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>生成与 SysPostMapper.xml 一致的岗位筛选条件。</summary>
public static class SysPostSqlBuilder
{
    /// <summary>岗位编码/名称使用 LIKE 包含匹配，状态使用等值匹配。</summary>
    /// <param name="query">岗位查询条件。</param>
    /// <returns>参数化 SQL 条件。</returns>
    public static SysPostSqlParts BuildWhere(SysPostQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var conditions = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        AddLike(conditions, parameters, "post_code", "@postCode", query.PostCode);
        AddLike(conditions, parameters, "post_name", "@postName", query.PostName);
        AddEqual(conditions, parameters, "status", "@status", query.Status);
        return new SysPostSqlParts(
            conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", conditions), parameters);
    }

    private static void AddLike(ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} LIKE CONCAT('%', {parameter}, '%')");
        parameters.Add(parameter, value);
    }

    private static void AddEqual(ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} = {parameter}");
        parameters.Add(parameter, value);
    }
}
