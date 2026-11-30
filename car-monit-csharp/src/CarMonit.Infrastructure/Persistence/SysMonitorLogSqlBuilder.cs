/*
 * @description 将 Java 两个监控日志 Mapper 的动态条件转换为参数化 MySQL SQL。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>生成日志查询 WHERE 子句与绑定参数；不接受请求控制的表名、列名或排序片段。</summary>
public static class SysMonitorLogSqlBuilder
{
    /// <summary>生成登录日志过滤条件。</summary>
    /// <param name="query">登录日志查询条件。</param>
    /// <returns>WHERE SQL 和具名参数。</returns>
    public static SqlParts BuildLogin(SysLogininforQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateDateRange(query.BeginTime, query.EndTime);
        var clauses = new List<string>();
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        AddContains(clauses, parameters, "ipaddr", "@ipaddr", query.Ipaddr);
        AddExact(clauses, parameters, "status", "@status", query.Status);
        AddContains(clauses, parameters, "user_name", "@userName", query.UserName);
        AddDateRange(clauses, parameters, "login_time", query.BeginTime, query.EndTime);
        return new SqlParts(clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses), parameters);
    }

    /// <summary>生成操作日志过滤条件。</summary>
    /// <param name="query">操作日志查询条件。</param>
    /// <returns>WHERE SQL 和具名参数。</returns>
    /// <exception cref="ArgumentException">businessTypes 中包含非整数值时抛出。</exception>
    public static SqlParts BuildOper(SysOperLogQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateDateRange(query.BeginTime, query.EndTime);
        var clauses = new List<string>();
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        AddContains(clauses, parameters, "title", "@title", query.Title);
        if (query.BusinessType.HasValue)
        {
            clauses.Add("business_type = @businessType");
            parameters["@businessType"] = query.BusinessType.Value;
        }

        var businessTypes = ParseBusinessTypes(query.BusinessTypes);
        if (businessTypes.Count > 0)
        {
            var names = new List<string>();
            for (var index = 0; index < businessTypes.Count; index++)
            {
                var name = "@businessType" + index;
                names.Add(name);
                parameters[name] = businessTypes[index];
            }
            clauses.Add("business_type IN (" + string.Join(", ", names) + ")");
        }

        if (query.Status.HasValue)
        {
            clauses.Add("status = @status");
            parameters["@status"] = query.Status.Value;
        }
        AddContains(clauses, parameters, "oper_name", "@operName", query.OperName);
        AddDateRange(clauses, parameters, "oper_time", query.BeginTime, query.EndTime);
        return new SqlParts(clauses.Count == 0 ? "" : "WHERE " + string.Join(" AND ", clauses), parameters);
    }

    private static void AddContains(
        ICollection<string> clauses,
        IDictionary<string, object?> parameters,
        string column,
        string parameter,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        clauses.Add(column + " LIKE CONCAT('%', " + parameter + ", '%')");
        parameters[parameter] = value.Trim();
    }

    private static void AddExact(
        ICollection<string> clauses,
        IDictionary<string, object?> parameters,
        string column,
        string parameter,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        clauses.Add(column + " = " + parameter);
        parameters[parameter] = value.Trim();
    }

    private static void AddDateRange(
        ICollection<string> clauses,
        IDictionary<string, object?> parameters,
        string column,
        DateTime? begin,
        DateTime? end)
    {
        if (begin.HasValue)
        {
            clauses.Add(column + " >= @beginTime");
            parameters["@beginTime"] = DateTime.SpecifyKind(begin.Value.Date, DateTimeKind.Unspecified);
        }

        if (end.HasValue)
        {
            clauses.Add(column + " < @endExclusive");
            parameters["@endExclusive"] = DateTime.SpecifyKind(end.Value.Date.AddDays(1), DateTimeKind.Unspecified);
        }
    }

    private static IReadOnlyList<int> ParseBusinessTypes(string[]? values)
    {
        if (values is null || values.Length == 0) return [];
        var result = new SortedSet<int>();
        foreach (var value in values)
        {
            foreach (var item in (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!int.TryParse(item, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    throw new ArgumentException("businessTypes 只能包含整数业务类型码。", nameof(values));
                result.Add(parsed);
            }
        }
        return result.ToArray();
    }

    private static void ValidateDateRange(DateTime? begin, DateTime? end)
    {
        if (begin.HasValue && end.HasValue && begin.Value.Date > end.Value.Date)
            throw new ArgumentException("开始日期不能晚于结束日期。");
    }

    /// <summary>持有安全 WHERE 子句和参数集合。</summary>
    /// <param name="WhereSql">WHERE 子句；无过滤时为空。</param>
    /// <param name="Parameters">具名参数集合。</param>
    public sealed record SqlParts(string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
}
