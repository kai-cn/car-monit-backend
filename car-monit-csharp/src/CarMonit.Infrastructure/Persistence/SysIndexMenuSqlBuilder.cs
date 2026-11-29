/*
 * @description 参数化构建 Java SysIndexMenuMapper 的可收藏菜单查询条件。
 * @author GPT-6
 * @date 2026-11-29 23:25:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>常用菜单候选 SQL 查询片段及参数。</summary>
public sealed record SysIndexMenuSqlParts(string FromWhere, IReadOnlyDictionary<string, object> Parameters);

/// <summary>保留 Java 菜单类型、可见性、叶子节点、用户角色授权和已收藏排除规则。</summary>
public static class SysIndexMenuSqlBuilder
{
    /// <summary>构造可收藏菜单查询的 FROM/WHERE 片段。</summary>
    /// <param name="query">子菜单名称和父菜单名称包含筛选。</param>
    /// <param name="userId">当前 JWT 主体 userId；1 为 Java 管理员。</param>
    /// <returns>固定 SQL 结构和参数化筛选值。</returns>
    public static SysIndexMenuSqlParts BuildCandidates(SysIndexMenuQuery query, long userId)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        var sql = new System.Text.StringBuilder("""
            FROM sys_menu t1
            INNER JOIN sys_menu t2 ON t2.menu_id = t1.parent_id
            WHERE t1.menu_type='C'
              AND t1.visible='0'
              AND NOT EXISTS (
                SELECT 1 FROM sys_index_menu tim
                WHERE tim.del_flag='0' AND tim.menu_id=t1.menu_id AND tim.user_id=@userId
              )
              AND NOT EXISTS (
                SELECT 1 FROM sys_menu t3
                WHERE t3.menu_type='C' AND t3.parent_id=t1.menu_id
              )
            """);
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["@userId"] = userId
        };

        if (userId != 1)
        {
            sql.Append("""
                
                AND EXISTS (
                    SELECT 1
                    FROM sys_role_menu rm
                    INNER JOIN sys_user_role ur ON ur.role_id = rm.role_id
                    WHERE rm.menu_id=t1.menu_id AND ur.user_id=@userId
                )
                """);
        }

        AddLike(sql, parameters, "t1.menu_name", "@menuName", query.MenuName);
        AddLike(sql, parameters, "t2.menu_name", "@menuName2", query.MenuName2);
        return new SysIndexMenuSqlParts(sql.ToString(), parameters);
    }

    private static void AddLike(
        System.Text.StringBuilder sql,
        IDictionary<string, object> parameters,
        string column,
        string parameter,
        string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        sql.Append($" AND {column} LIKE CONCAT('%', {parameter}, '%')");
        parameters.Add(parameter, value);
    }
}
