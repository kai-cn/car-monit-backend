using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造与 Java CarInfoMapper.xml 对齐的参数化查询片段。</summary>
/// <remarks>动态字段名不来自请求；所有筛选值均绑定参数，避免将用户输入拼入 SQL 语法。</remarks>
public static class CarInfoSqlBuilder
{
    private const string FromSql = """
        FROM car_info t
        LEFT JOIN sys_user su ON su.user_id = t.create_by
        LEFT JOIN sys_dept sd ON sd.dept_id = t.eps_id
        """;

    /// <summary>根据车辆 DTO 生成列表查询的 FROM、WHERE 和参数集合。</summary>
    /// <param name="query">Java CarInfo 查询模型映射。</param>
    /// <returns>可用于列表和 COUNT 的同一过滤条件。</returns>
    public static CarInfoSqlParts Build(CarInfo query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var clauses = new List<string>
        {
            "t.del_flag = '0'",
            """
            NOT EXISTS (
                SELECT 1
                FROM (
                    SELECT car_no,
                           SUM(CASE WHEN status = '0' THEN 1 ELSE 0 END) AS except_num,
                           COUNT(1) AS count_num
                    FROM car_except_record
                    WHERE del_flag = '0'
                    GROUP BY car_no
                ) exception_state
                WHERE exception_state.car_no = t.car_no
                  AND exception_state.count_num > 0
                  AND exception_state.except_num = 0
            )
            """
        };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        AddExact(clauses, parameters, "t.id", "id", query.Id);
        AddExact(clauses, parameters, "t.car_no", "carNo", query.CarNo);
        AddExact(clauses, parameters, "t.car_type", "carType", query.CarType);
        AddExact(clauses, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        AddExact(clauses, parameters, "t.car_num", "carNum", query.CarNum);
        AddLike(clauses, parameters, "t.escaped_type", "escapedType", query.EscapedType);
        AddLike(clauses, parameters, "t.escaped_type_name", "escapedTypeName", query.EscapedTypeName);
        AddExact(clauses, parameters, "t.escaped_amount", "escapedAmount", query.EscapedAmount);
        AddExact(clauses, parameters, "t.escaped_num", "escapedNum", query.EscapedNum);
        AddExact(clauses, parameters, "t.return_amount", "returnAmount", query.ReturnAmount);
        AddExact(clauses, parameters, "t.total_amount", "totalAmount", query.TotalAmount);
        AddExact(clauses, parameters, "t.charge_amount", "chargeAmount", query.ChargeAmount);
        AddExact(clauses, parameters, "t.dif_amount", "difAmount", query.DifAmount);
        AddExact(clauses, parameters, "t.auit_org_id", "auitOrgId", query.AuitOrgId);
        AddLike(clauses, parameters, "t.auit_org_name", "auitOrgName", query.AuitOrgName);
        AddExact(clauses, parameters, "t.is_white", "isWhite", query.IsWhite);
        AddExact(clauses, parameters, "t.white_remark", "whiteRemark", query.WhiteRemark);
        AddExact(clauses, parameters, "t.file_ids", "fileIds", query.FileIds);
        AddExact(clauses, parameters, "t.brand", "brand", query.Brand);
        AddExact(clauses, parameters, "t.plate_color", "plateColor", query.PlateColor);
        AddExact(clauses, parameters, "t.plate_type", "plateType", query.PlateType);
        AddExact(clauses, parameters, "t.car_color", "carColor", query.CarColor);
        AddExact(clauses, parameters, "t.data_source", "dataSource", query.DataSource);
        AddLike(clauses, parameters, "t.data_source_name", "dataSourceName", query.DataSourceName);
        AddExact(clauses, parameters, "t.last_pass_time", "lastPassTime", query.LastPassTime?.ToDateTime(TimeOnly.MinValue));
        AddExact(clauses, parameters, "t.last_pass_picture", "lastPassPicture", query.LastPassPicture);
        AddExact(clauses, parameters, "t.last_pass_type", "lastPassType", query.LastPassType);
        AddExact(clauses, parameters, "t.last_pass_address", "lastPassAddress", query.LastPassAddress);
        AddExact(clauses, parameters, "t.last_pass_longitude", "lastPassLongitude", query.LastPassLongitude);
        AddExact(clauses, parameters, "t.last_pass_latitude", "lastPassLatitude", query.LastPassLatitude);
        AddExact(clauses, parameters, "t.last_pass_cardirection", "lastPassCardirection", query.LastPassCardirection);
        AddExact(clauses, parameters, "t.road_section_id", "roadSectionId", query.RoadSectionId);
        AddExact(clauses, parameters, "t.section_code", "sectionCode", query.SectionCode);
        AddLike(clauses, parameters, "t.road_section_name", "roadSectionName", query.RoadSectionName);
        AddExact(clauses, parameters, "t.next_pass_time", "nextPassTime", query.NextPassTime?.ToDateTime(TimeOnly.MinValue));
        AddExact(clauses, parameters, "t.next_pass_type", "nextPassType", query.NextPassType);
        AddExact(clauses, parameters, "t.next_pass_address", "nextPassAddress", query.NextPassAddress);
        AddExact(clauses, parameters, "t.next_pass_longitude", "nextPassLongitude", query.NextPassLongitude);
        AddExact(clauses, parameters, "t.next_pass_latitude", "nextPassLatitude", query.NextPassLatitude);
        AddExact(clauses, parameters, "t.track_id", "trackId", query.TrackId);
        AddExact(clauses, parameters, "t.org_id", "orgId", query.OrgId);
        AddExact(clauses, parameters, "t.org_code", "orgCode", query.OrgCode);
        AddLike(clauses, parameters, "t.org_name", "orgName", query.OrgName);
        AddExact(clauses, parameters, "t.gantry_code", "gantryCode", query.GantryCode);
        AddExact(clauses, parameters, "t.road_code", "roadCode", query.RoadCode);
        AddLike(clauses, parameters, "t.road_name", "roadName", query.RoadName);
        AddExact(clauses, parameters, "t.toll_code", "tollCode", query.TollCode);
        AddLike(clauses, parameters, "t.toll_name", "tollName", query.TollName);
        AddLike(clauses, parameters, "t.link_name", "linkName", query.LinkName);
        AddExact(clauses, parameters, "t.link_phone", "linkPhone", query.LinkPhone);
        AddExact(clauses, parameters, "t.fwqbm", "fwqbm", query.Fwqbm);
        AddExact(clauses, parameters, "t.fwqmc", "fwqmc", query.Fwqmc);
        AddExact(clauses, parameters, "t.back_col1", "backCol1", query.BackCol1);
        AddExact(clauses, parameters, "t.back_col2", "backCol2", query.BackCol2);
        AddExact(clauses, parameters, "t.status", "status", query.Status);
        AddExact(clauses, parameters, "t.sort", "sort", query.Sort);
        AddExact(clauses, parameters, "t.eps_id", "epsId", query.EpsId);
        AddExact(clauses, parameters, "t.tenant_id", "tenantId", query.TenantId);
        AddExact(clauses, parameters, "t.create_by", "createBy", query.CreateBy);
        AddLike(clauses, parameters, "t.car_no", "carNoQuery", query.CarNoQuery);
        AddLike(clauses, parameters, "sd.dept_name", "createInfo", query.CreateInfo);

        if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
        {
            clauses.Add("t.create_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d')");
            parameters["@applyTime1"] = query.ApplyTime1.Trim();
        }

        if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
        {
            clauses.Add("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2, '%Y-%m-%d'), INTERVAL 1 DAY)");
            parameters["@applyTime2"] = query.ApplyTime2.Trim();
        }

        if (string.Equals(query.Flag, "noTrack", StringComparison.Ordinal))
        {
            clauses.Add("NOT EXISTS (SELECT 1 FROM zdata_trail_tracks tr WHERE tr.plate_key = t.car_no)");
        }

        return new CarInfoSqlParts(FromSql, "WHERE " + string.Join(" AND ", clauses), parameters);
    }

    private static void AddExact(
        ICollection<string> clauses,
        IDictionary<string, object?> parameters,
        string column,
        string name,
        object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        clauses.Add($"{column} = @{name}");
        parameters[$"@{name}"] = value is string stringValue ? stringValue.Trim() : value;
    }

    private static void AddLike(
        ICollection<string> clauses,
        IDictionary<string, object?> parameters,
        string column,
        string name,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        clauses.Add($"{column} LIKE CONCAT('%', @{name}, '%')");
        parameters[$"@{name}"] = value.Trim();
    }
}

/// <summary>车辆列表查询 SQL 的组成部分。</summary>
/// <param name="FromSql">固定的 FROM 与 JOIN 子句。</param>
/// <param name="WhereSql">由受控列名和参数化值组成的 WHERE 子句。</param>
/// <param name="Parameters">SQL 参数名到参数值的映射。</param>
public sealed record CarInfoSqlParts(
    string FromSql,
    string WhereSql,
    IReadOnlyDictionary<string, object?> Parameters);
