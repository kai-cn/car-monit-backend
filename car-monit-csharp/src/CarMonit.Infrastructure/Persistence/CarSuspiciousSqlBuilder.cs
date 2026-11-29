/*
 * @description 将 Java CarSuspiciousMapper.xml 当前库/历史库筛选字段映射为参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>可疑车辆列表的安全 SQL 构造器。</summary>
public static class CarSuspiciousSqlBuilder
{
    /// <summary>构建 CarSuspiciousMapper.selectCarSuspiciousList 的 FROM 和 WHERE。</summary>
    /// <param name="query">可疑车辆条件。</param>
    /// <param name="history">true 表示读取 car_suspicious_back 历史表。</param>
    /// <returns>静态 SQL 片段与命名参数值。</returns>
    public static CarSuspiciousSqlParts Build(CarSuspiciousQuery query, bool history = false)
    {
        ArgumentNullException.ThrowIfNull(query);
        var table = history ? "car_suspicious_back" : "car_suspicious";
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.plate_color", "plateColor", query.PlateColor);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.car_num", "carNum", query.CarNum);
        Exact(where, parameters, "t.pass_type", "passType", query.PassType);
        Exact(where, parameters, "t.in_station_id", "inStationId", query.InStationId);
        Exact(where, parameters, "t.in_station", "inStation", query.InStation);
        Exact(where, parameters, "t.in_time", "inTime", query.InTime);
        Exact(where, parameters, "t.out_station_id", "outStationId", query.OutStationId);
        Exact(where, parameters, "t.out_station", "outStation", query.OutStation);
        Exact(where, parameters, "t.out_time", "outTime", query.OutTime);
        Exact(where, parameters, "t.gantry_station_id", "gantryStationId", query.GantryStationId);
        Exact(where, parameters, "t.gantryt_station", "gantrytStation", query.GantrytStation);
        Exact(where, parameters, "t.gantry_time", "gantryTime", query.GantryTime);
        Exact(where, parameters, "t.file_ids", "fileIds", query.FileIds);
        Exact(where, parameters, "t.out_gantry_station_id", "outGantryStationId", query.OutGantryStationId);
        Exact(where, parameters, "t.out_gantryt_station", "outGantrytStation", query.OutGantrytStation);
        Exact(where, parameters, "t.out_gantry_time", "outGantryTime", query.OutGantryTime);
        Exact(where, parameters, "t.out_file_ids", "outFileIds", query.OutFileIds);
        Exact(where, parameters, "t.escaped_type", "escapedType", query.EscapedType);
        Contains(where, parameters, "t.escaped_type_name", "escapedTypeName", query.EscapedTypeName);
        Exact(where, parameters, "t.escaped_num", "escapedNum", query.EscapedNum);
        Exact(where, parameters, "t.is_except", "isExcept", query.IsExcept);
        Exact(where, parameters, "t.except_remark", "exceptRemark", query.ExceptRemark);
        Exact(where, parameters, "t.except_file_ids", "exceptFileIds", query.ExceptFileIds);
        Exact(where, parameters, "t.check_status", "checkStatus", query.CheckStatus);
        Exact(where, parameters, "t.org_id", "orgId", query.OrgId);
        Contains(where, parameters, "t.org_name", "orgName", query.OrgName);
        Exact(where, parameters, "t.is_white", "isWhite", query.IsWhite);
        Exact(where, parameters, "t.white_remark", "whiteRemark", query.WhiteRemark);
        Exact(where, parameters, "t.white_file_ids", "whiteFileIds", query.WhiteFileIds);
        Exact(where, parameters, "t.road_code", "roadCode", query.RoadCode);
        Contains(where, parameters, "t.road_name", "roadName", query.RoadName);

        // NOTE: Java Mapper deliberately searches route/section selections inside its track_names snapshot.
        var sectionCode = NormalizeSectionCode(query.SectionCode);
        Contains(where, parameters, "t.track_names", "sectionCode", sectionCode);
        Contains(where, parameters, "t.track_names", "sectionName", query.SectionName);
        var trackNames = !string.IsNullOrWhiteSpace(query.Code) ? query.Code : query.TrackNames;
        Contains(where, parameters, "t.track_names", "trackNames", trackNames);

        Exact(where, parameters, "t.track_id", "trackId", query.TrackId);
        Exact(where, parameters, "t.track_josn", "trackJosn", query.TrackJosn);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);
        Contains(where, parameters, "t.car_no", "carNoQuery", query.CarNoQuery);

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

        return new CarSuspiciousSqlParts(
            $"FROM {table} t",
            "WHERE " + string.Join(" AND ", where),
            parameters,
            history ? "ORDER BY t.id" : "ORDER BY t.out_time DESC, t.id");
    }

    private static string? NormalizeSectionCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().TrimEnd(',');
        return normalized.Contains("all", StringComparison.OrdinalIgnoreCase) ? null : normalized;
    }

    private static void Exact(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void Contains(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        where.Add(column + " LIKE @" + name);
        parameters["@" + name] = "%" + value.Trim() + "%";
    }
}

/// <summary>可疑车辆查询语句公共片段。</summary>
public sealed record CarSuspiciousSqlParts(
    string FromSql,
    string WhereSql,
    IReadOnlyDictionary<string, object?> Parameters,
    string OrderBySql);
