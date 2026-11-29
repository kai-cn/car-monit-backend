/*
 * @description 将 Java CarTrackInfoMapper.xml 的精确条件、路段模糊条件和时间范围转成参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>car_track_info 查询 SQL 构造器。</summary>
public static class CarTrackInfoSqlBuilder
{
    /// <summary>构造列表与 COUNT 共用的 FROM/WHERE SQL。</summary>
    public static CarTrackInfoSqlParts Build(CarTrackInfoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.longitude", "longitude", query.Longitude);
        Exact(where, parameters, "t.latitude", "latitude", query.Latitude);
        Exact(where, parameters, "t.device_type", "deviceType", query.DeviceType);
        Exact(where, parameters, "t.device_no", "deviceNo", query.DeviceNo);
        Exact(where, parameters, "t.lane_no", "laneNo", query.LaneNo);
        Exact(where, parameters, "t.snap_time", "snapTime", query.SnapTime);
        Exact(where, parameters, "t.receive_time", "receiveTime", query.ReceiveTime);
        Exact(where, parameters, "t.snap_pic", "snapPic", query.SnapPic);
        Exact(where, parameters, "t.road_section_id", "roadSectionId", query.RoadSectionId);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.status", "status", query.Status);
        Exact(where, parameters, "t.sort", "sort", query.Sort);
        Exact(where, parameters, "t.eps_id", "epsId", query.EpsId);
        Exact(where, parameters, "t.tenant_id", "tenantId", query.TenantId);
        Exact(where, parameters, "t.create_by", "createBy", query.CreateBy);

        if (!string.IsNullOrWhiteSpace(query.RoadSectionName))
        {
            where.Add("t.road_section_name LIKE @roadSectionName");
            parameters["@roadSectionName"] = "%" + query.RoadSectionName.Trim() + "%";
        }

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

        return new CarTrackInfoSqlParts(
            "FROM car_track_info t",
            "WHERE " + string.Join(" AND ", where),
            parameters);
    }

    private static void Exact(
        ICollection<string> where, IDictionary<string, object?> parameters,
        string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string stringValue ? stringValue.Trim() : value;
    }
}

/// <summary>轨迹管理记录查询 SQL 公共片段。</summary>
public sealed record CarTrackInfoSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
