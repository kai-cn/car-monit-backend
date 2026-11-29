using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造与 Java CarFeeRecordMapper.xml 一致的收费记录参数化筛选条件。</summary>
public static class CarFeeRecordSqlBuilder
{
    /// <summary>生成列表和 COUNT 共用的 WHERE 条件。</summary>
    /// <param name="query">收费记录筛选条件。</param>
    /// <returns>固定 FROM、WHERE 和参数集合。</returns>
    public static CarFeeRecordSqlParts Build(CarFeeRecordQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.in_station_id", "inStationId", query.InStationId);
        Exact(where, parameters, "t.in_station", "inStation", query.InStation);
        Exact(where, parameters, "t.in_time", "inTime", query.InTime?.ToDateTime(TimeOnly.MinValue));
        Exact(where, parameters, "t.out_station_id", "outStationId", query.OutStationId);
        Exact(where, parameters, "t.out_station", "outStation", query.OutStation);
        Exact(where, parameters, "t.out_time", "outTime", query.OutTime?.ToDateTime(TimeOnly.MinValue));
        Exact(where, parameters, "t.charge_type", "chargeType", query.ChargeType);
        Exact(where, parameters, "t.amount", "amount", query.Amount);
        Exact(where, parameters, "t.except_id", "exceptId", query.ExceptId);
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
        return new CarFeeRecordSqlParts("FROM car_fee_record t", "WHERE " + string.Join(" AND ", where), parameters);
    }

    private static void Exact(ICollection<string> where, IDictionary<string, object?> parameters, string column, string name, object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add(column + " = @" + name);
        parameters["@" + name] = value is string stringValue ? stringValue.Trim() : value;
    }
}

/// <summary>收费记录 SQL 的公共片段。</summary>
public sealed record CarFeeRecordSqlParts(string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
