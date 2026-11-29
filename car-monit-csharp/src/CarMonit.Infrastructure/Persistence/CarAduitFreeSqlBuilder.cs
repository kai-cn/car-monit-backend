using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>按 Java CarAduitFreeMapper.xml 生成参数化查询筛选条件。</summary>
public static class CarAduitFreeSqlBuilder
{
    /// <summary>构造补缴处理明细的列表查询片段。</summary>
    public static CarAduitFreeSqlParts Build(CarAduitFreeQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where=new List<string>{"t.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        Exact(where,parameters,"t.id","id",query.Id);
        Exact(where,parameters,"t.confirm_id","confirmId",query.ConfirmId);
        Exact(where,parameters,"t.car_id","carId",query.CarId);
        Like(where,parameters,"t.car_no","carNo",query.CarNo);
        Exact(where,parameters,"t.car_type","carType",query.CarType);
        Exact(where,parameters,"t.car_vehicle","carVehicle",query.CarVehicle);
        Exact(where,parameters,"t.org_id","orgId",query.OrgId);
        Like(where,parameters,"d.dept_name","orgName",query.OrgName);
        Exact(where,parameters,"t.user_ids","userIds",query.UserIds);
        Exact(where,parameters,"t.user_names","userNames",query.UserNames);
        Exact(where,parameters,"t.amount","amount",query.Amount);
        Exact(where,parameters,"t.back_col1","backCol1",query.BackCol1);
        Exact(where,parameters,"t.back_col2","backCol2",query.BackCol2);
        Exact(where,parameters,"t.status","status",query.Status);
        Exact(where,parameters,"t.sort","sort",query.Sort);
        Exact(where,parameters,"t.eps_id","epsId",query.EpsId);
        Exact(where,parameters,"t.tenant_id","tenantId",query.TenantId);
        Exact(where,parameters,"t.create_by","createBy",query.CreateBy);
        return new(
            "FROM car_aduit_free t LEFT JOIN sys_dept d ON d.dept_id=t.org_id AND d.del_flag='0'",
            "WHERE "+string.Join(" AND ",where),
            "ORDER BY t.create_time,t.id",
            parameters);
    }

    private static void Exact(ICollection<string>w,IDictionary<string,object?>p,string col,string name,object? value)
    {
        if(value is null||value is string s&&string.IsNullOrWhiteSpace(s))return;
        w.Add($"{col}=@{name}");p[$"@{name}"]=value is string text?text.Trim():value;
    }
    private static void Like(ICollection<string>w,IDictionary<string,object?>p,string col,string name,string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        w.Add($"{col} LIKE CONCAT('%',@{name},'%')");p[$"@{name}"]=value.Trim();
    }
}

/// <summary>补缴处理明细列表 SQL 片段。</summary>
public sealed record CarAduitFreeSqlParts(string FromSql,string WhereSql,string OrderBySql,IReadOnlyDictionary<string,object?> Parameters);
