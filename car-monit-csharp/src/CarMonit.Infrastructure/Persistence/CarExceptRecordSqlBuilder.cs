using System.Globalization;
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>生成与 CarExceptRecordMapper.xml 一致的参数化查询条件。</summary>
public static class CarExceptRecordSqlBuilder
{
    /// <summary>构造默认列表或录入单位列表查询的 SQL 过滤片段。</summary>
    /// <param name="query">异常流水查询字段。</param>
    /// <param name="organizationMode">true 时采用单位列表的创建日范围及差额倒序业务规则。</param>
    /// <returns>列表和 COUNT 共用的固定 FROM/WHERE 及绑定参数。</returns>
    public static CarExceptRecordSqlParts Build(CarExceptRecordQuery query, bool organizationMode = false)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);

        Exact(where,parameters,"t.id","id",query.Id);
        Exact(where,parameters,"t.car_id","carId",query.CarId);
        Exact(where,parameters,"t.car_no","carNo",query.CarNo);
        Exact(where,parameters,"t.car_type","carType",query.CarType);
        Exact(where,parameters,"t.car_vehicle","carVehicle",query.CarVehicle);
        Exact(where,parameters,"t.car_num","carNum",query.CarNum);
        Exact(where,parameters,"t.pass_type","passType",query.PassType);
        Exact(where,parameters,"t.in_station_id","inStationId",query.InStationId);
        Like(where,parameters,"t.in_station","inStation",query.InStation);
        Exact(where,parameters,"t.in_time","inTime",query.InTime);
        Exact(where,parameters,"t.out_station_id","outStationId",query.OutStationId);
        Like(where,parameters,"t.out_station","outStation",query.OutStation);
        Exact(where,parameters,"t.out_time","outTime",query.OutTime);
        Exact(where,parameters,"t.total_amount","totalAmount",query.TotalAmount);
        Exact(where,parameters,"t.charge_amount","chargeAmount",query.ChargeAmount);
        Exact(where,parameters,"t.dif_amount","difAmount",query.DifAmount);
        Exact(where,parameters,"t.escaped_type","escapedType",query.EscapedType);
        Exact(where,parameters,"t.back_col1","backCol1",query.BackCol1);
        Exact(where,parameters,"t.back_col2","backCol2",query.BackCol2);
        Exact(where,parameters,"t.status","status",query.Status);
        Exact(where,parameters,"t.sort","sort",query.Sort);
        Exact(where,parameters,"t.eps_id","epsId",query.EpsId);
        Exact(where,parameters,"t.tenant_id","tenantId",query.TenantId);
        Exact(where,parameters,"t.create_by","createBy",query.CreateBy);

        if (organizationMode)
        {
            if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
                AddDateRange(where,parameters,"t.create_time",">=","applyTime1",query.ApplyTime1,dayPrecision:true);
            if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
                AddDateRange(where,parameters,"t.create_time","<","applyTime2",query.ApplyTime2,dayPrecision:true,exclusiveEnd:true);
            var orgId = !string.IsNullOrWhiteSpace(query.OrgId)
                ? query.OrgId.Trim()
                : query.EpsId?.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(orgId))
            {
                where.Add("t.eps_id = @orgId");
                parameters["@orgId"] = orgId;
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(query.ApplyTime1))
                AddDateRange(where,parameters,"t.in_time",">=","applyTime1",query.ApplyTime1);
            if (!string.IsNullOrWhiteSpace(query.ApplyTime2))
                AddDateRange(where,parameters,"t.out_time","<=","applyTime2",query.ApplyTime2);
        }

        if (!string.IsNullOrWhiteSpace(query.ApplyTime3))
            AddDateRange(where,parameters,"t.out_time",">=","applyTime3",query.ApplyTime3);
        if (!string.IsNullOrWhiteSpace(query.ApplyTime4))
            AddDateRange(where,parameters,"t.out_time","<=","applyTime4",query.ApplyTime4);

        Like(where,parameters,"t.car_no","carNoQuery",query.CarNoQuery);
        if (!string.IsNullOrWhiteSpace(query.ExceptIds))
        {
            where.Add("FIND_IN_SET(t.id, @exceptIds) > 0");
            parameters["@exceptIds"] = query.ExceptIds.Trim();
        }

        return new CarExceptRecordSqlParts(
            "FROM car_except_record t LEFT JOIN sys_user su ON su.user_id = t.create_by LEFT JOIN sys_dept sd ON sd.dept_id = t.eps_id",
            "WHERE " + string.Join(" AND ",where),
            parameters,
            organizationMode ? "ORDER BY t.dif_amount DESC, t.id" : "ORDER BY t.create_time DESC, t.id");
    }

    private static void Exact(
        ICollection<string> where, IDictionary<string,object?> parameters,
        string column,string name,object? value)
    {
        if (value is null || value is string text && string.IsNullOrWhiteSpace(text)) return;
        where.Add($"{column} = @{name}");
        parameters[$"@{name}"] = value is string s ? s.Trim() : value;
    }

    private static void Like(
        ICollection<string> where, IDictionary<string,object?> parameters,
        string column,string name,string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        where.Add($"{column} LIKE CONCAT('%', @{name}, '%')");
        parameters[$"@{name}"] = value.Trim();
    }

    private static void AddDateRange(
        ICollection<string> where, IDictionary<string,object?> parameters,
        string column,string operation,string name,string value,
        bool dayPrecision = false,bool exclusiveEnd = false)
    {
        var expression = dayPrecision
            ? exclusiveEnd
                ? $"DATE_ADD(STR_TO_DATE(@{name}, '%Y-%m-%d'), INTERVAL 1 DAY)"
                : $"STR_TO_DATE(@{name}, '%Y-%m-%d')"
            : $"STR_TO_DATE(@{name}, '%Y-%m-%d %H:%i:%s')";
        where.Add($"{column} {operation} {expression}");
        parameters[$"@{name}"] = value.Trim();
    }
}

/// <summary>异常流水 SQL 查询片段。</summary>
public sealed record CarExceptRecordSqlParts(
    string FromSql,
    string WhereSql,
    IReadOnlyDictionary<string,object?> Parameters,
    string OrderBySql);
