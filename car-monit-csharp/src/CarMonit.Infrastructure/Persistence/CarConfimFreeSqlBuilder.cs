using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>按 Java CarConfimFreeMapper.xml 生成参数化查询条件。</summary>
public static class CarConfimFreeSqlBuilder
{
    /// <summary>构造有效确认补缴单列表查询片段。</summary>
    public static CarConfimFreeSqlParts Build(CarConfimFree query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where=new List<string>{"t.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        Exact(where,parameters,"t.id","id",query.Id);
        Exact(where,parameters,"t.car_id","carId",query.CarId);
        Exact(where,parameters,"t.car_no","carNo",query.CarNo);
        Exact(where,parameters,"t.car_type","carType",query.CarType);
        Exact(where,parameters,"t.car_vehicle","carVehicle",query.CarVehicle);
        Like(where,parameters,"t.link_name","linkName",query.LinkName);
        Exact(where,parameters,"t.link_phone","linkPhone",query.LinkPhone);
        Exact(where,parameters,"t.org_id","orgId",query.OrgId);
        Like(where,parameters,"sd.dept_name","orgName",query.OrgName);
        Exact(where,parameters,"t.user_ids","userIds",query.UserIds);
        Exact(where,parameters,"t.user_names","userNames",query.UserNames);
        Exact(where,parameters,"t.amount","amount",query.Amount);
        Exact(where,parameters,"t.escaped_types","escapedTypes",query.EscapedTypes);
        Exact(where,parameters,"t.back_col1","backCol1",query.BackCol1);
        Exact(where,parameters,"t.back_col2","backCol2",query.BackCol2);
        Exact(where,parameters,"t.status","status",query.Status);
        Exact(where,parameters,"t.sort","sort",query.Sort);
        Exact(where,parameters,"t.eps_id","epsId",query.EpsId);
        Exact(where,parameters,"t.tenant_id","tenantId",query.TenantId);
        Exact(where,parameters,"t.create_by","createBy",query.CreateBy);
        Like(where,parameters,"t.car_no","carNoQuery",query.CarNoQuery);
        if(!string.IsNullOrWhiteSpace(query.ExceptIdsQuery))
        {
            where.Add("FIND_IN_SET(t.id,@exceptIds)>0");
            parameters["@exceptIds"]=query.ExceptIdsQuery.Trim();
        }
        AddTime(where,parameters,"t.create_time",">=","applyTime1",query.ApplyTime1,"%Y-%m-%d %H:%i:%s");
        AddTime(where,parameters,"t.create_time","<=","applyTime2",query.ApplyTime2,"%Y-%m-%d %H:%i:%s");
        AddTime(where,parameters,"t.create_time",">=","applyTime3",query.ApplyTime3,"%Y-%m-%d");
        if(!string.IsNullOrWhiteSpace(query.ApplyTime4))
        {
            where.Add("t.create_time<DATE_ADD(STR_TO_DATE(@applyTime4,'%Y-%m-%d'),INTERVAL 1 DAY)");
            parameters["@applyTime4"]=query.ApplyTime4.Trim();
        }
        return new(
            "FROM car_confim_free t LEFT JOIN sys_dept sd ON sd.dept_id=t.org_id",
            "WHERE "+string.Join(" AND ",where),
            "ORDER BY t.create_time DESC,t.id",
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
    private static void AddTime(ICollection<string>w,IDictionary<string,object?>p,string col,string op,string name,string? value,string format)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        w.Add($"{col}{op}STR_TO_DATE(@{name},'{format}')");p[$"@{name}"]=value.Trim();
    }
}

/// <summary>确认补缴单列表 SQL 片段。</summary>
public sealed record CarConfimFreeSqlParts(string FromSql,string WhereSql,string OrderBySql,IReadOnlyDictionary<string,object?> Parameters);
