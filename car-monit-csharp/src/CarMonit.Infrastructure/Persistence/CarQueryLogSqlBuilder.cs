using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造与 Java CarQueryLogMapper.xml 一致的参数化筛选 SQL。</summary>
public static class CarQueryLogSqlBuilder
{
    /// <summary>生成列表与 COUNT 共用筛选片段。</summary>
    /// <param name="query">审计记录筛选条件。</param>
    /// <returns>固定 FROM、WHERE 和绑定参数。</returns>
    public static CarQueryLogSqlParts Build(CarQueryLogQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.user_id", "userId", query.UserId);
        Like(where, parameters, "t.user_name", "userName", query.UserName);
        Exact(where, parameters, "t.user_ip", "userIp", query.UserIp);
        Exact(where, parameters, "t.model_type", "modelType", query.ModelType);
        Exact(where, parameters, "t.menu_point", "menuPoint", query.MenuPoint);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);

        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            where.Add("t.create_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime1"] = query.ApplyTime1.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            where.Add("t.create_time <= STR_TO_DATE(@applyTime2, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime2"] = query.ApplyTime2.Trim();
        }

        return new CarQueryLogSqlParts("FROM car_query_log t", "WHERE " + string.Join(" AND ", where), parameters);
    }

    private static void Exact(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string textValue ? textValue.Trim() : value;
    }

    private static void Like(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add(column + " LIKE CONCAT('%', @" + name + ", '%')");
        parameters["@" + name] = value.Trim();
    }
}

/// <summary>查询审计记录 SQL 的可复用片段。</summary>
public sealed record CarQueryLogSqlParts(string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
