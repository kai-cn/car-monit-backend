/*
 * @description 将 Java SysPostMapper 的动态筛选条件转换为参数化 MySQL SQL。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>岗位列表动态 SQL 及参数集合。</summary>
/// <param name="WhereClause">以 WHERE 开始的 SQL 条件；无筛选时为空字符串。</param>
/// <param name="Parameters">必须通过 DbParameter 绑定的查询值。</param>
public sealed record SysPostSqlParts(
    string WhereClause,
    IReadOnlyDictionary<string, object> Parameters);

/// <summary>生成与 SysPostMapper.xml 一致的岗位筛选条件。</summary>
public static class SysPostSqlBuilder
{
    /// <summary>构建岗位编码/名称包含匹配及状态精确匹配条件。</summary>
    /// <param name="query">待转换的岗位查询条件。</param>
    /// <returns>SQL 条件与参数；不包含任何调用方 SQL 片段。</returns>
    /// <exception cref="ArgumentNullException">query 为 null 时抛出。</exception>
    public static SysPostSqlParts BuildWhere(SysPostQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var conditions = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);

        AddLike(conditions, parameters, "post_code", "@postCode", query.PostCode);
        AddLike(conditions, parameters, "post_name", "@postName", query.PostName);
        AddEqual(conditions, parameters, "status", "@status", query.Status);

        return new SysPostSqlParts(
            conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", conditions),
            parameters);
    }

    private static void AddLike(
        ICollection<string> conditions,
        IDictionary<string, object> parameters,
        string column,
        string parameter,
        string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} LIKE CONCAT('%', {parameter}, '%')");
        parameters.Add(parameter, value);
    }

    private static void AddEqual(
        ICollection<string> conditions,
        IDictionary<string, object> parameters,
        string column,
        string parameter,
        string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} = {parameter}");
        parameters.Add(parameter, value);
    }
}
