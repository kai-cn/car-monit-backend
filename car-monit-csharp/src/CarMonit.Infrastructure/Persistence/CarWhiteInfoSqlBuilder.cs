using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造与 Java CarWhiteInfoMapper.xml 一致的白名单参数化查询条件。</summary>
public static class CarWhiteInfoSqlBuilder
{
    /// <summary>生成固定 JOIN、WHERE 和参数集合。</summary>
    /// <param name="query">白名单筛选字段。</param>
    /// <returns>可复用于列表与 COUNT 的 SQL 片段。</returns>
    public static CarWhiteInfoSqlParts Build(CarWhiteInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.plate_color", "plateColor", query.PlateColor);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Like(where, parameters, "t.car_no", "carNoQuery", query.CarNoQuery);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.car_num", "carNum", query.CarNum);
        Exact(where, parameters, "t.file_ids", "fileIds", query.FileIds);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);
        return new CarWhiteInfoSqlParts(
            """
            FROM car_white_info t
            LEFT JOIN sys_user su ON su.user_id = t.create_by
            LEFT JOIN sys_dept sd ON sd.dept_id = t.eps_id
            """,
            "WHERE " + string.Join(" AND ", where), parameters);
    }

    private static void Exact(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add($"{column} = @{name}");
        parameters[$"@{name}"] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void Like(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add($"{column} LIKE CONCAT('%', @{name}, '%')");
        parameters[$"@{name}"] = value.Trim();
    }
}

/// <summary>白名单查询 SQL 的公共片段。</summary>
public sealed record CarWhiteInfoSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
