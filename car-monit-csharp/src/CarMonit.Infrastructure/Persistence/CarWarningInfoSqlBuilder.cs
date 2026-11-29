using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>生成与 Java CarWarningInfoMapper.xml 一致的参数化 SQL 条件。</summary>
public static class CarWarningInfoSqlBuilder
{
    /// <summary>构建列表及 COUNT 共用的筛选语句。</summary>
    /// <param name="query">预警记录查询条件。</param>
    /// <returns>固定 JOIN、WHERE 与 SQL 参数映射。</returns>
    public static CarWarningInfoSqlParts Build(CarWarningInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Like(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.car_num", "carNum", query.CarNum);
        Exact(where, parameters, "t.in_station_id", "inStationId", query.InStationId);
        Exact(where, parameters, "t.in_station", "inStation", query.InStation);
        Exact(where, parameters, "t.in_time", "inTime", query.InTime);
        Exact(where, parameters, "t.gantry_station_id", "gantryStationId", query.GantryStationId);
        Like(where, parameters, "t.gantryt_station", "gantrytStation", query.GantrytStation);
        Exact(where, parameters, "t.gantry_time", "gantryTime", query.GantryTime);
        Exact(where, parameters, "t.file_ids", "fileIds", query.FileIds);
        Exact(where, parameters, "t.next_pass_time", "nextPassTime", query.NextPassTime);
        Exact(where, parameters, "t.next_pass_type", "nextPassType", query.NextPassType);
        Exact(where, parameters, "t.next_pass_address", "nextPassAddress", query.NextPassAddress);
        Exact(where, parameters, "t.next_pass_longitude", "nextPassLongitude", query.NextPassLongitude);
        Exact(where, parameters, "t.next_pass_latitude", "nextPassLatitude", query.NextPassLatitude);
        Like(where, parameters, "t.track_names", "roadCode", query.RoadCode);
        Like(where, parameters, "t.road_name", "roadName", query.RoadName);
        Like(where, parameters, "t.track_names", "sectionCode", query.SectionCode);
        Like(where, parameters, "t.section_name", "sectionName", query.SectionName);
        Exact(where, parameters, "t.track_id", "trackId", query.TrackId);
        Exact(where, parameters, "t.track_josn", "trackJosn", query.TrackJosn);
        Like(where, parameters, "t.track_names", "trackNames", query.TrackNames);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);
        Like(where, parameters, "t.car_no", "carNoQuery", query.CarNoQuery);
        Like(where, parameters, "c.escaped_type", "escapedType", query.EscapedType);
        Exact(where, parameters, "c.plate_color", "plateColor", query.PlateColor);

        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            where.Add("t.in_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime1"] = query.ApplyTime1.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            where.Add("t.in_time <= STR_TO_DATE(@applyTime2, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime2"] = query.ApplyTime2.Trim();
        }

        if (query.Flag == "curDate")
        {
            where.Add("c.status = '1'");
            Exact(where, parameters, "t.back_col1", "flagTime", query.FlagTime);
        }
        else if (query.Flag == "histhory")
        {
            where.Add("t.back_col1 <> @flagTime");
            parameters["@flagTime"] = query.FlagTime ?? "";
        }

        AddAnyContains(where, parameters, "track_names", "sectionCodeList", query.SectionCodeList);
        AddAnyContains(where, parameters, "track_names", "codeList", query.CodeList);

        return new CarWarningInfoSqlParts(
            "FROM car_warning_info t LEFT JOIN car_info c ON t.car_id = c.id",
            "WHERE " + string.Join(" AND ", where),
            parameters);
    }

    private static void AddAnyContains(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, IReadOnlyList<string> values)
    {
        var normalized = values.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return;
        var alternatives = new List<string>(normalized.Length);
        for (var index = 0; index < normalized.Length; index++)
        {
            var parameterName = $"@{name}{index}";
            alternatives.Add($"{column} LIKE CONCAT('%', {parameterName}, '%')");
            parameters[parameterName] = normalized[index];
        }
        where.Add("(" + string.Join(" OR ", alternatives) + ")");
    }

    private static void Exact(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add($"{column} = @{name}");
        parameters[$"@{name}"] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void Like(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add($"{column} LIKE CONCAT('%', @{name}, '%')");
        parameters[$"@{name}"] = value.Trim();
    }
}

/// <summary>预警车辆 SQL 的固定查询部分及参数。</summary>
public sealed record CarWarningInfoSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
