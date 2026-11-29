/*
 * @description 将 Java CarSuspiciousCheckMapper.xml 筛选条件构造为参数化 SQL。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>人工核实明细 SQL Builder。</summary>
public static class CarSuspiciousCheckSqlBuilder
{
    /// <summary>构造列表查询 FROM 和 WHERE 条件。</summary>
    public static CarSuspiciousCheckSqlParts Build(CarSuspiciousCheckQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where = new List<string> { "t.del_flag = '0'" };
        var parameters = new Dictionary<string, object?>(StringComparer.Ordinal);
        Exact(where, parameters, "t.id", "id", query.Id);
        Exact(where, parameters, "t.car_id", "carId", query.CarId);
        Exact(where, parameters, "t.car_no", "carNo", query.CarNo);
        Exact(where, parameters, "t.suspicous_flag", "suspicousFlag", query.SuspicousFlag);
        Exact(where, parameters, "t.attachments", "attachments", query.Attachments);
        Exact(where, parameters, "t.escaped_type", "escapedType", query.EscapedType);
        Exact(where, parameters, "t.back_col1", "backCol1", query.BackCol1);
        Exact(where, parameters, "t.charge_amount", "chargeAmount", query.ChargeAmount);
        Exact(where, parameters, "t.total_amount", "totalAmount", query.TotalAmount);
        Exact(where, parameters, "t.back_col2", "backCol2", query.BackCol2);
        Exact(where, parameters, "t.dif_amount", "difAmount", query.DifAmount);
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

        return new CarSuspiciousCheckSqlParts(
            "FROM car_suspicious_check t", "WHERE " + string.Join(" AND ", where), parameters);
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

/// <summary>人工核实明细 SQL 片段。</summary>
public sealed record CarSuspiciousCheckSqlParts(
    string FromSql, string WhereSql, IReadOnlyDictionary<string, object?> Parameters);
