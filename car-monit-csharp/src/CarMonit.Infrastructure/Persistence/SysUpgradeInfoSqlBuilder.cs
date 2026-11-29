/*
 * @description 参数化构建 Java SysUpgradeInfoMapper 的升级记录查询条件。
 * @author GPT-6
 * @date 2026-11-29 23:35:00
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>升级记录列表 SQL WHERE 片段和参数值集合。</summary>
public sealed record SysUpgradeInfoSqlParts(string WhereClause, IReadOnlyDictionary<string, object> Parameters);

/// <summary>将 Java Mapper 等值条件转换为固定列名的参数化 MySQL 表达式。</summary>
public static class SysUpgradeInfoSqlBuilder
{
    /// <summary>生成有效记录与所有非空精确筛选条件。</summary>
    public static SysUpgradeInfoSqlParts BuildWhere(SysUpgradeInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var conditions = new List<string> { "t.del_flag='0'" };
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        AddEqual(conditions, values, "t.id", "@id", query.Id);
        AddEqual(conditions, values, "t.ver", "@ver", query.Ver);
        AddEqual(conditions, values, "t.info", "@info", query.Info);
        AddEqual(conditions, values, "t.back_col1", "@backCol1", query.BackCol1);
        AddEqual(conditions, values, "t.eps_id", "@epsId", query.EpsId);
        AddEqual(conditions, values, "t.tenant_id", "@tenantId", query.TenantId);
        AddEqual(conditions, values, "t.create_by", "@createBy", query.CreateBy);
        return new SysUpgradeInfoSqlParts(" WHERE " + string.Join(" AND ", conditions), values);
    }

    private static void AddEqual<T>(
        ICollection<string> conditions, IDictionary<string, object> values,
        string column, string parameter, T? value) where T : struct
    {
        if (!value.HasValue) return;
        conditions.Add($"{column}={parameter}");
        values.Add(parameter, value.Value);
    }

    private static void AddEqual(
        ICollection<string> conditions, IDictionary<string, object> values,
        string column, string parameter, string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        conditions.Add($"{column}={parameter}");
        values.Add(parameter, value);
    }
}
