using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>按 Java CarWarningInfoMapper.xml 生成参数化预警查询。</summary>
public static class CarWarningInfoSqlBuilder
{
    /// <summary>构造列表、分页和计数查询复用的筛选片段。</summary>
    public static CarWarningInfoSqlParts Build(CarWarningInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var p = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where,p,"t.id","id",query.Id);
        Exact(where,p,"t.car_id","carId",query.CarId);
        Like(where,p,"t.car_no","carNo",query.CarNo);
        Exact(where,p,"t.car_type","carType",query.CarType);
        Exact(where,p,"t.car_vehicle","carVehicle",query.CarVehicle);
        Exact(where,p,"t.car_num","carNum",query.CarNum);
        Exact(where,p,"t.in_station_id","inStationId",query.InStationId);
        Exact(where,p,"t.in_station","inStation",query.InStation);
        Exact(where,p,"t.in_time","inTime",query.InTime);
        Exact(where,p,"t.gantry_station_id","gantryStationId",query.GantryStationId);
        Like(where,p,"t.gantryt_station","gantrytStation",query.GantrytStation);
        Exact(where,p,"t.gantry_time","gantryTime",query.GantryTime);
        Exact(where,p,"t.file_ids","fileIds",query.FileIds);
        Exact(where,p,"t.next_pass_time","nextPassTime",query.NextPassTime);
        Exact(where,p,"t.next_pass_type","nextPassType",query.NextPassType);
        Exact(where,p,"t.next_pass_address","nextPassAddress",query.NextPassAddress);
        Exact(where,p,"t.next_pass_longitude","nextPassLongitude",query.NextPassLongitude);
        Exact(where,p,"t.next_pass_latitude","nextPassLatitude",query.NextPassLatitude);
        Like(where,p,"t.track_names","roadCode",query.RoadCode);
        Like(where,p,"t.road_name","roadName",query.RoadName);
        Like(where,p,"t.track_names","sectionCode",query.SectionCode);
        Like(where,p,"t.section_name","sectionName",query.SectionName);
        Exact(where,p,"t.track_id","trackId",query.TrackId);
        Exact(where,p,"t.track_josn","trackJosn",query.TrackJosn);
        Like(where,p,"t.track_names","trackNames",query.TrackNames);
        Exact(where,p,"t.back_col1","backCol1",query.BackCol1);
        Exact(where,p,"t.back_col2","backCol2",query.BackCol2);
        Exact(where,p,"t.status","status",query.Status);
        Exact(where,p,"t.sort","sort",query.Sort);
        Exact(where,p,"t.eps_id","epsId",query.EpsId);
        Exact(where,p,"t.tenant_id","tenantId",query.TenantId);
        Exact(where,p,"t.create_by","createBy",query.CreateBy);
        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            where.Add("t.in_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d %H:%i:%s')");
            p["@applyTime1"] = query.ApplyTime1.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            where.Add("t.in_time <= STR_TO_DATE(@applyTime2, '%Y-%m-%d %H:%i:%s')");
            p["@applyTime2"] = query.ApplyTime2.Trim();
        }
        Like(where,p,"t.car_no","carNoQuery",query.CarNoQuery);
        if (query.Flag == "curDate")
        {
            where.Add("c.status = '1'");
            Exact(where,p,"t.back_col1","flagTime",query.FlagTime);
        }
        else if (query.Flag == "histhory" && !string.IsNullOrWhiteSpace(query.FlagTime))
        {
            where.Add("t.back_col1 <> @flagTime");
            p["@flagTime"] = query.FlagTime.Trim();
        }
        Like(where,p,"c.escaped_type","escapedType",query.EscapedType);
        Exact(where,p,"c.plate_color","plateColor",query.PlateColor);
        AnyContains(where,p,"t.track_names","sectionCodeList",query.SectionCodeList);
        AnyContains(where,p,"t.track_names","codeList",query.CodeList);
        return new("FROM car_warning_info t LEFT JOIN car_info c ON t.car_id = c.id",
            "WHERE " + string.Join(" AND ",where),p);
    }

    private static void Exact(ICollection<string> w, IDictionary<string,object?> p,string col,string name,object? value)
    {
        if (value is null || value is string s && string.IsNullOrWhiteSpace(s)) return;
        w.Add($"{col} = @{name}");
        p[$"@{name}"] = value is string text ? text.Trim() : value;
    }
    private static void Like(ICollection<string> w, IDictionary<string,object?> p,string col,string name,string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        w.Add($"{col} LIKE CONCAT('%', @{name}, '%')");
        p[$"@{name}"] = value.Trim();
    }
    private static void AnyContains(ICollection<string> w, IDictionary<string,object?> p,string col,string prefix,IReadOnlyList<string> values)
    {
        var list = values.Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal).ToArray();
        if (list.Length == 0) return;
        var clauses = new List<string>(list.Length);
        for (var i=0;i<list.Length;i++)
        {
            var key=$"@{prefix}{i}";
            clauses.Add($"{col} LIKE CONCAT('%', {key}, '%')");
            p[key]=list[i].Trim();
        }
        w.Add("(" + string.Join(" OR ",clauses) + ")");
    }
}

/// <summary>预警车辆 SQL 片段。</summary>
public sealed record CarWarningInfoSqlParts(string FromSql,string WhereSql,IReadOnlyDictionary<string,object?> Parameters);
