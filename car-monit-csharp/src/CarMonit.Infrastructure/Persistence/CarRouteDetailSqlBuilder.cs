using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造与 Java CarRouteDetailMapper.xml 条件匹配的参数化查询。</summary>
public static class CarRouteDetailSqlBuilder
{
    /// <summary>生成列表和 COUNT 共用的过滤条件。</summary>
    /// <param name="query">常用路线明细筛选条件。</param>
    /// <returns>FROM、WHERE 和 SQL 参数集合。</returns>
    public static CarRouteDetailSqlParts Build(CarRouteDetailQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.route_id", "routeId", query.RouteId);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.data_source", "dataSource", query.DataSource);
        Like(where, parameters, "t.data_source_name", "dataSourceName", query.DataSourceName);
        Exact(where, parameters, "t.last_pass_time", "lastPassTime", query.LastPassTime?.ToDateTime(TimeOnly.MinValue));
        Exact(where, parameters, "t.last_pass_picture", "lastPassPicture", query.LastPassPicture);
        Exact(where, parameters, "t.last_pass_type", "lastPassType", query.LastPassType);
        Exact(where, parameters, "t.last_pass_address", "lastPassAddress", query.LastPassAddress);
        Exact(where, parameters, "t.last_pass_longitude", "lastPassLongitude", query.LastPassLongitude);
        Exact(where, parameters, "t.last_pass_latitude", "lastPassLatitude", query.LastPassLatitude);
        Exact(where, parameters, "t.last_pass_cardirection", "lastPassCardirection", query.LastPassCardirection);
        Exact(where, parameters, "t.road_section_id", "roadSectionId", query.RoadSectionId);
        Like(where, parameters, "t.road_section_name", "roadSectionName", query.RoadSectionName);
        Exact(where, parameters, "t.next_pass_time", "nextPassTime", query.NextPassTime?.ToDateTime(TimeOnly.MinValue));
        Exact(where, parameters, "t.next_pass_type", "nextPassType", query.NextPassType);
        Exact(where, parameters, "t.next_pass_address", "nextPassAddress", query.NextPassAddress);
        Exact(where, parameters, "t.next_pass_longitude", "nextPassLongitude", query.NextPassLongitude);
        Exact(where, parameters, "t.next_pass_latitude", "nextPassLatitude", query.NextPassLatitude);
        Exact(where, parameters, "t.org_id", "orgId", query.OrgId);
        Like(where, parameters, "t.org_name", "orgName", query.OrgName);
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

        return new CarRouteDetailSqlParts(
            "FROM car_route_detail t",
            "WHERE " + string.Join(" AND ", where),
            parameters);
    }

    private static void Exact(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void Like(ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add(column + " LIKE CONCAT('%', @" + name + ", '%')");
        parameters["@" + name] = value.Trim();
    }
}

/// <summary>路线明细 SQL 查询片段。</summary>
public sealed record CarRouteDetailSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
