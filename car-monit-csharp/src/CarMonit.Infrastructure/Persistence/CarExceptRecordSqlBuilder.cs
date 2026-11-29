/*
 * @description 从 CarExceptRecordMapper.xml 中提取的查询条件构造为参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>追缴异常记录 SQL Builder。</summary>
public static class CarExceptRecordSqlBuilder
{
    /// <summary>创建共用列表和 COUNT 的 FROM/WHERE/ORDER BY 语句片段。</summary>
    public static CarExceptRecordSqlParts Build(CarExceptRecordQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string>();
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        where.Add("`del_flag` = '0'");
        if (!string.IsNullOrWhiteSpace(query.Id))
        {
            where.Add("`id` = @id");
            parameters["@id"] = query.Id!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.CarId))
        {
            where.Add("`car_id` = @carId");
            parameters["@carId"] = query.CarId!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.CarNo))
        {
            where.Add("`car_no` = @carNo");
            parameters["@carNo"] = query.CarNo!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.CarType))
        {
            where.Add("`car_type` = @carType");
            parameters["@carType"] = query.CarType!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.CarVehicle))
        {
            where.Add("`car_vehicle` = @carVehicle");
            parameters["@carVehicle"] = query.CarVehicle!.Trim();
        }
        if (query.CarNum.HasValue)
        {
            where.Add("`car_num` = @carNum");
            parameters["@carNum"] = query.CarNum!.Value;
        }
        if (!string.IsNullOrWhiteSpace(query.PassType))
        {
            where.Add("`pass_type` = @passType");
            parameters["@passType"] = query.PassType!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.InStationId))
        {
            where.Add("`in_station_id` = @inStationId");
            parameters["@inStationId"] = query.InStationId!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.InStation))
        {
            where.Add("t.in_station LIKE CONCAT('%', @inStation, '%')");
            parameters["@inStation"] = query.InStation.Trim();
        }
        if (query.InTime.HasValue)
        {
            where.Add("`in_time` = @inTime");
            parameters["@inTime"] = query.InTime!.Value;
        }
        if (!string.IsNullOrWhiteSpace(query.OutStationId))
        {
            where.Add("`out_station_id` = @outStationId");
            parameters["@outStationId"] = query.OutStationId!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.OutStation))
        {
            where.Add("t.out_station LIKE CONCAT('%', @outStation, '%')");
            parameters["@outStation"] = query.OutStation.Trim();
        }
        if (query.OutTime.HasValue)
        {
            where.Add("`out_time` = @outTime");
            parameters["@outTime"] = query.OutTime!.Value;
        }
        if (query.TotalAmount.HasValue)
        {
            where.Add("`total_amount` = @totalAmount");
            parameters["@totalAmount"] = query.TotalAmount!.Value;
        }
        if (query.ChargeAmount.HasValue)
        {
            where.Add("`charge_amount` = @chargeAmount");
            parameters["@chargeAmount"] = query.ChargeAmount!.Value;
        }
        if (query.DifAmount.HasValue)
        {
            where.Add("`dif_amount` = @difAmount");
            parameters["@difAmount"] = query.DifAmount!.Value;
        }
        if (!string.IsNullOrWhiteSpace(query.EscapedType))
        {
            where.Add("`escaped_type` = @escapedType");
            parameters["@escapedType"] = query.EscapedType!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.BackCol1))
        {
            where.Add("`back_col1` = @backCol1");
            parameters["@backCol1"] = query.BackCol1!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.BackCol2))
        {
            where.Add("`back_col2` = @backCol2");
            parameters["@backCol2"] = query.BackCol2!.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            where.Add("`status` = @status");
            parameters["@status"] = query.Status!.Trim();
        }
        if (query.Sort.HasValue)
        {
            where.Add("`sort` = @sort");
            parameters["@sort"] = query.Sort!.Value;
        }
        if (query.EpsId.HasValue)
        {
            where.Add("`eps_id` = @epsId");
            parameters["@epsId"] = query.EpsId!.Value;
        }
        if (query.TenantId.HasValue)
        {
            where.Add("`tenant_id` = @tenantId");
            parameters["@tenantId"] = query.TenantId!.Value;
        }
        if (query.CreateBy.HasValue)
        {
            where.Add("`create_by` = @createBy");
            parameters["@createBy"] = query.CreateBy!.Value;
        }
        if (query.InTime.HasValue)
        {
            where.Add("`out_time` >= @inTime");
            parameters["@inTime"] = query.InTime!.Value;
        }
        if (!string.IsNullOrWhiteSpace(query.applyTime1))
        {
            where.Add("t.in_time >= STR_TO_DATE(@applyTime1, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime1"] = query.applyTime1.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.applyTime2))
        {
            where.Add("t.out_time <= STR_TO_DATE(@applyTime2, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime2"] = query.applyTime2.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.applyTime3))
        {
            where.Add("t.out_time >= STR_TO_DATE(@applyTime3, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime3"] = query.applyTime3.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.applyTime4))
        {
            where.Add("t.out_time <= STR_TO_DATE(@applyTime4, '%Y-%m-%d %H:%i:%s')");
            parameters["@applyTime4"] = query.applyTime4.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.carNoQuery))
        {
            where.Add("t.car_no LIKE CONCAT('%', @carNoQuery, '%')");
            parameters["@carNoQuery"] = query.carNoQuery.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.ExceptIds))
        {
            var ids = query.ExceptIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal).ToArray();
            if (ids.Length > 500)
            {
                throw new ArgumentOutOfRangeException(nameof(query.ExceptIds), "异常流水 ID 筛选最多允许 500 个值。");
            }
            if (ids.Length == 0)
            {
                where.Add("1 = 0");
            }
            else
            {
                var names = new List<string>(ids.Length);
                for (var index = 0; index < ids.Length; index++)
                {
                    var name = "@exceptId" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    names.Add(name);
                    parameters[name] = ids[index];
                }
                where.Add("id IN (" + string.Join(", ", names) + ")");
            }
        }
        if (query.OrgId.HasValue)
        {
            where.Add("`eps_id` = @orgId");
            parameters["@orgId"] = query.OrgId!.Value;
        }
        return new CarExceptRecordSqlParts(
            "FROM car_except_record t",
            where.Count == 0 ? "" : "WHERE " + string.Join(" AND ", where),
            parameters,
            "ORDER BY t.create_time desc,t.id");
    }
}

/// <summary>异常追缴记录查询语句片段。</summary>
public sealed record CarExceptRecordSqlParts(
    string FromSql,
    string WhereSql,
    IReadOnlyDictionary<string, object?> Parameters,
    string OrderBySql);
