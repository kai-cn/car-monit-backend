/*
 * @description 将 Java CarRouteInfoMapper.xml 的所有精确条件和整日时间范围转换为参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>常用路线主档查询 SQL Builder。</summary>
public static class CarRouteInfoSqlBuilder
{
    /// <summary>构造列表和 COUNT 共用的 FROM/WHERE 条件。</summary>
    /// <param name="query">待转换查询条件。</param>
    /// <returns>仅含静态 SQL 标识符和参数占位符的查询片段。</returns>
    public static CarRouteInfoSqlParts Build(CarRouteInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.car_num", "carNum", query.CarNum);
        Exact(where, parameters, "t.start_address", "startAddress", query.StartAddress);
        Exact(where, parameters, "t.start_longitude", "startLongitude", query.StartLongitude);
        Exact(where, parameters, "t.start_latitude", "startLatitude", query.StartLatitude);
        Exact(where, parameters, "t.end_address", "endAddress", query.EndAddress);
        Exact(where, parameters, "t.end_longitude", "endLongitude", query.EndLongitude);
        Exact(where, parameters, "t.end_latitude", "endLatitude", query.EndLatitude);
        Exact(where, parameters, "t.route_detail", "routeDetail", query.RouteDetail);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);

        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            where.Add("t.create_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d')");
            parameters["@applyTime1"] = query.ApplyTime1.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            where.Add("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2, '%Y-%m-%d'), INTERVAL 1 DAY)");
            parameters["@applyTime2"] = query.ApplyTime2.Trim();
        }

        return new CarRouteInfoSqlParts(
            "FROM car_route_info t",
            "WHERE " + string.Join(" AND ", where),
            parameters);
    }

    private static void Exact(
        ICollection<string> where,
        IDictionary<string, object?> parameters,
        string column,
        string name,
        object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string stringValue ? stringValue.Trim() : value;
    }
}

/// <summary>常用路线查询 SQL 片段。</summary>
public sealed record CarRouteInfoSqlParts(
    string FromSql,
    string WhereSql,
    IReadOnlyDictionary<string, object?> Parameters);
