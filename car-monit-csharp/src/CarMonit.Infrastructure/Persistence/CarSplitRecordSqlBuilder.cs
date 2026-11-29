/*
 * @description 将 Java CarSplitRecordMapper.xml 精确筛选和整日时间范围转换为参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>拆分流水查询 SQL 构造器。</summary>
public static class CarSplitRecordSqlBuilder
{
    /// <summary>构造列表和 COUNT 共用的 WHERE 条件。</summary>
    /// <param name="query">拆分流水筛选条件。</param>
    /// <returns>FROM/WHERE 与命名 SQL 参数。</returns>
    public static CarSplitRecordSqlParts Build(CarSplitRecordQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.car_type", "carType", query.CarType);
        Exact(where, parameters, "t.car_vehicle", "carVehicle", query.CarVehicle);
        Exact(where, parameters, "t.pass_type", "passType", query.PassType);
        Exact(where, parameters, "t.in_station_id", "inStationId", query.InStationId);
        Exact(where, parameters, "t.in_station", "inStation", query.InStation);
        Exact(where, parameters, "t.in_time", "inTime", query.InTime);
        Exact(where, parameters, "t.out_station_id", "outStationId", query.OutStationId);
        Exact(where, parameters, "t.out_station", "outStation", query.OutStation);
        Exact(where, parameters, "t.out_time", "outTime", query.OutTime);
        Exact(where, parameters, "t.amount", "amount", query.Amount);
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

        return new CarSplitRecordSqlParts(
            "FROM car_split_record t",
            "WHERE " + string.Join(" AND ", where),
            parameters);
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
}

/// <summary>拆分流水查询 SQL 片段。</summary>
public sealed record CarSplitRecordSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
