/*
 * @description 参数化构建 Java SysMenuMapper 的管理员/用户菜单列表 SQL。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>菜单列表 SQL 与绑定参数集合。</summary>
/// <param name="CommandText">完整 SELECT SQL。</param>
/// <param name="Parameters">必须通过 DbParameter 绑定的值。</param>
public sealed record SysMenuSqlParts(string CommandText, IReadOnlyDictionary<string, object> Parameters);

/// <summary>仅使用固定列名及参数化值，生成管理员全量菜单或当前用户授权菜单查询。</summary>
public static class SysMenuSqlBuilder
{
    private const string Columns = """
        m.menu_id, m.menu_name, m.parent_id, m.order_num, m.path, m.component,
        m.is_frame, m.is_cache, m.menu_type, m.visible, m.status,
        IFNULL(m.perms, '') AS perms, m.icon, m.create_time
        """;

    /// <summary>构建菜单 SELECT SQL；userId=1 时不连接授权表，与 Java 管理员分支一致。</summary>
    /// <param name="query">菜单筛选条件。</param>
    /// <param name="userId">已验证登录用户主键。</param>
    /// <returns>完整查询 SQL 和安全参数。</returns>
    public static SysMenuSqlParts BuildList(SysMenuQuery query, long userId)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        var conditions = new List<string>();
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        AddLike(conditions, parameters, "m.menu_name", "@menuName", query.MenuName);
        AddEqual(conditions, parameters, "m.visible", "@visible", query.Visible);
        AddEqual(conditions, parameters, "m.status", "@status", query.Status);

        var sql = userId == 1
            ? $"SELECT DISTINCT {Columns} FROM sys_menu m"
            : $"""
                SELECT DISTINCT {Columns}
                FROM sys_menu m
                LEFT JOIN sys_role_menu rm ON m.menu_id = rm.menu_id
                LEFT JOIN sys_user_role ur ON rm.role_id = ur.role_id
                LEFT JOIN sys_role ro ON ur.role_id = ro.role_id
                WHERE ur.user_id = @userId
                """;

        if (userId != 1)
            parameters.Add("@userId", userId);
        if (conditions.Count > 0)
        {
            sql += userId == 1 ? " WHERE " : " AND ";
            sql += string.Join(" AND ", conditions);
        }

        sql += " ORDER BY m.parent_id, m.order_num";
        return new SysMenuSqlParts(sql, parameters);
    }

    private static void AddLike(
        ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} LIKE CONCAT('%', {parameter}, '%')");
        parameters.Add(parameter, value);
    }

    private static void AddEqual(
        ICollection<string> conditions, IDictionary<string, object> parameters,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column} = {parameter}");
        parameters.Add(parameter, value);
    }
}
