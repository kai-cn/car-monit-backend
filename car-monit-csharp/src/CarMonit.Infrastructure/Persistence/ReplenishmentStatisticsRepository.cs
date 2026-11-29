/*
 * @description 按 Java CarConfimFreeMapper/CarAduitFreeMapper SQL 口径实现参数化统计查询。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>确认补缴、异常追缴及堵漏增收统计仓储。</summary>
/// <param name="connectionFactory">后台 GaussDB/MySQL Provider 连接工厂；本仓储依赖已迁移 SQL 语法能力。</param>
public sealed class ReplenishmentStatisticsRepository(IDbConnectionFactory connectionFactory) : IReplenishmentStatisticsRepository
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<ReplenishmentEscapeStat>> GetEscapeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"a.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddDateRange(where,parameters,"a.create_time",query.ApplyTime1,query.ApplyTime2);
        AddExact(where,parameters,"a.escaped_type","escapedType",query.EscapedType);
        AddOrganizationPrefix(where,parameters,"a.eps_id",query.OrgId,query.OrgCode);
        command.CommandText="SELECT a.escaped_type, " +
            "COALESCE(SUM(COALESCE(a.dif_amount,0)),0) AS escaped_amount, " +
            "COUNT(DISTINCT a.car_no) AS car_number " +
            "FROM car_except_record a WHERE "+string.Join(" AND ",where)+
            " GROUP BY a.escaped_type ORDER BY a.escaped_type";
        AddParameters(command,parameters);
        var rows=new List<ReplenishmentEscapeStat>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new ReplenishmentEscapeStat
            {
                EscapedType=ReadString(reader,"escaped_type"),
                EscapedAmount=ReadDecimal(reader,"escaped_amount"),
                Number=ReadInt(reader,"car_number")
            });
        }
        return rows;
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentSummaryStat> GetConfirmSummaryAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"a.del_flag='0'","a.status='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddDateRange(where,parameters,"a.create_time",query.ApplyTime1,query.ApplyTime2);
        AddOrganizationPrefix(where,parameters,"a.org_id",null,query.OrgCode);
        command.CommandText="SELECT COALESCE(SUM(COALESCE(a.amount,0)+COALESCE(a.aduit_amount,0)),0) AS escaped_amount, " +
            "COUNT(DISTINCT a.car_no) AS car_number FROM car_confim_free a WHERE "+string.Join(" AND ",where);
        AddParameters(command,parameters);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))return new ReplenishmentSummaryStat();
        return new ReplenishmentSummaryStat
        {
            EscapedAmount=ReadDecimal(reader,"escaped_amount"),
            Number=ReadInt(reader,"car_number")
        };
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentSummaryStat> GetAuditSummaryAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"a.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddDateRange(where,parameters,"a.create_time",query.ApplyTime1,query.ApplyTime2);
        AddOrganizationPrefix(where,parameters,"a.eps_id",null,query.OrgCode);
        command.CommandText="SELECT COALESCE(SUM(COALESCE(a.dif_amount,0)),0) AS escaped_amount, " +
            "COUNT(DISTINCT a.car_no) AS car_number FROM car_except_record a WHERE "+string.Join(" AND ",where);
        AddParameters(command,parameters);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))return new ReplenishmentSummaryStat();
        return new ReplenishmentSummaryStat
        {
            EscapedAmount=ReadDecimal(reader,"escaped_amount"),
            Number=ReadInt(reader,"car_number")
        };
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PcCarStatistics>> GetPcCarStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"a.del_flag='0'","d.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddDateRange(where,parameters,"a.create_time",query.ApplyTime1,query.ApplyTime2);
        AddExact(where,parameters,"a.escaped_type","escapedType",query.EscapedType);
        AddExact(where,parameters,"a.eps_id","orgId",query.OrgId);
        command.CommandText="SELECT d.dept_id AS org_id,d.dept_name AS org_name,a.escaped_type, " +
            "COALESCE(SUM(COALESCE(a.dif_amount,0)),0) AS escaped_amount, " +
            "COUNT(DISTINCT a.car_no) AS car_number " +
            "FROM car_except_record a INNER JOIN sys_dept d ON d.dept_id=a.eps_id " +
            "WHERE "+string.Join(" AND ",where)+
            " GROUP BY d.dept_id,d.dept_name,a.escaped_type ORDER BY d.dept_id,a.escaped_type";
        AddParameters(command,parameters);
        var grouped=new Dictionary<string,PcCarAccumulator>(StringComparer.Ordinal);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var orgId=ReadString(reader,"org_id")??"";
            if(!grouped.TryGetValue(orgId,out var accumulator))
            {
                accumulator=new PcCarAccumulator(orgId,ReadString(reader,"org_name"));
                grouped.Add(orgId,accumulator);
            }
            accumulator.Add(ReadString(reader,"escaped_type"),ReadInt(reader,"car_number"),ReadDecimal(reader,"escaped_amount"));
        }
        return grouped.Values.Select(item=>item.Build()).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ReplenishmentIncomeStat>> GetIncomeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var month=ParseMonth(query.StartDate);
        var queryDateType=string.IsNullOrWhiteSpace(query.QueryDateType)?"suo":query.QueryDateType.Trim();
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"a.del_flag='0'","d.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        if(string.Equals(queryDateType,"suo",StringComparison.OrdinalIgnoreCase))where.Add("a.status='0'");
        else if(!string.Equals(queryDateType,"zhan",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("queryDateType 仅支持 suo 或 zhan。",nameof(query));
        AddOrganizationPrefix(where,parameters,"a.org_id",null,query.OrgCode);
        if(month.HasValue)
        {
            where.Add("a.create_time>=@monthStart AND a.create_time<@monthEnd");
            parameters["@monthStart"]=month.Value;
            parameters["@monthEnd"]=month.Value.AddMonths(1);
        }
        AddDateRange(where,parameters,"a.create_time",query.ApplyTime1,query.ApplyTime2);
        where.Add(string.Equals(queryDateType,"zhan",StringComparison.OrdinalIgnoreCase)?"d.tree_leavel=3":"d.tree_leavel=2");
        command.CommandText="SELECT a.org_id,d.dept_name AS org_name,COALESCE(SUM(COALESCE(a.amount,0)),0) AS amount, " +
            "COUNT(DISTINCT a.car_no) AS car_number FROM (" +
            "SELECT car_no,amount,org_id,create_time,del_flag,status FROM car_confim_free WHERE del_flag='0' AND status='0' " +
            "UNION ALL " +
            "SELECT car_no,amount,org_id,create_time,del_flag,status FROM car_aduit_free WHERE del_flag='0') a " +
            "LEFT JOIN sys_dept d ON d.dept_id=a.org_id WHERE "+string.Join(" AND ",where)+
            " GROUP BY a.org_id,d.dept_name ORDER BY amount DESC,a.org_id";
        AddParameters(command,parameters);
        var rows=new List<ReplenishmentIncomeStat>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new ReplenishmentIncomeStat
            {
                OrgId=ReadString(reader,"org_id"),
                OrgName=ReadString(reader,"org_name"),
                Amount=ReadDecimal(reader,"amount"),
                CarNum=ReadInt(reader,"car_number")
            });
        }
        return rows;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PcIncomeStatistics>> GetPcIncomeStatisticsAsync(
        ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var where=new List<string>{"x.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddExact(where,parameters,"x.org_id","orgId",query.OrgId);
        AddLike(where,parameters,"x.car_no","carNo",query.CarNo);
        AddDateRange(where,parameters,"x.create_time",query.ApplyTime1,query.ApplyTime2);
        command.CommandText="SELECT x.org_id,x.org_name,COALESCE(SUM(COALESCE(x.amount,0)),0) AS amount, " +
            "COUNT(DISTINCT x.car_no) AS car_number FROM (" +
            "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag,a.status " +
            "FROM car_aduit_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id WHERE a.del_flag='0' AND a.status='0' " +
            "UNION ALL " +
            "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag,a.status " +
            "FROM car_confim_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id WHERE a.del_flag='0') x " +
            "WHERE "+string.Join(" AND ",where)+
            " GROUP BY x.org_id,x.org_name ORDER BY amount DESC,x.org_id";
        AddParameters(command,parameters);
        var rows=new List<PcIncomeStatistics>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new PcIncomeStatistics
            {
                OrgId=ReadString(reader,"org_id"),
                OrgName=ReadString(reader,"org_name"),
                Amount=ReadDecimal(reader,"amount"),
                CarNum=ReadInt(reader,"car_number")
            });
        }
        return rows;
    }

    /// <inheritdoc/>
    /// <inheritdoc/>
    public async Task<(IReadOnlyList<ReplenishmentIncomeDetail> Rows,long Total)> GetIncomeDetailsAsync(
        ReplenishmentStatisticsQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        var where=new List<string>{"x.del_flag='0'"};
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddExact(where,parameters,"x.org_id","orgId",query.OrgId);
        AddLike(where,parameters,"x.car_no","carNo",query.CarNo);
        AddDateRange(where,parameters,"x.create_time",query.ApplyTime1,query.ApplyTime2);
        var fromSql="FROM (" +
            "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag " +
            "FROM car_aduit_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id WHERE a.del_flag='0' " +
            "UNION ALL " +
            "SELECT a.org_id,d.dept_name AS org_name,a.car_no,a.amount,a.create_time,a.del_flag " +
            "FROM car_confim_free a LEFT JOIN sys_dept d ON d.dept_id=a.org_id WHERE a.del_flag='0') x";
        var whereSql=" WHERE "+string.Join(" AND ",where);
        await using var count=db.CreateCommand();
        count.CommandText="SELECT COUNT(1) "+fromSql+whereSql;
        AddParameters(count,parameters);
        var total=Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0L,CultureInfo.InvariantCulture);
        var size=Math.Clamp(pageSize,1,200);
        var page=Math.Max(1,pageNum);
        await using var command=db.CreateCommand();
        command.CommandText="SELECT x.car_no,x.org_id,x.org_name,x.amount,x.create_time "+fromSql+whereSql+
            " ORDER BY x.create_time DESC LIMIT @pageSize OFFSET @offset";
        AddParameters(command,parameters);
        AddParameter(command,"@pageSize",size);
        AddParameter(command,"@offset",checked((long)(page-1)*size));
        var rows=new List<ReplenishmentIncomeDetail>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            rows.Add(new ReplenishmentIncomeDetail
            {
                CarNo=ReadString(reader,"car_no"),
                OrgId=ReadString(reader,"org_id"),
                OrgName=ReadString(reader,"org_name"),
                Amount=ReadDecimal(reader,"amount"),
                CreateTime=ReadDate(reader,"create_time")
            });
        }
        return (rows,total);
    }

    private static void AddDateRange(ICollection<string> where,IDictionary<string,object?> parameters,string column,string? start,string? end)
    {
        var startDate=ParseDate(start);
        var endDate=ParseDate(end);
        if(startDate.HasValue&&endDate.HasValue&&startDate.Value>endDate.Value)
            throw new ArgumentException("统计开始日期不能晚于结束日期。");
        if(startDate.HasValue)
        {
            where.Add(column+">=@rangeStart");
            parameters["@rangeStart"]=startDate.Value;
        }
        if(endDate.HasValue)
        {
            where.Add(column+"<@rangeEndExclusive");
            parameters["@rangeEndExclusive"]=endDate.Value.AddDays(1);
        }
    }

    private static DateTime? ParseDate(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        var input=value.Trim();
        var formats=new[]{"yyyy-MM-dd","yyyy-MM-dd HH:mm:ss","yyyy-MM-dd'T'HH:mm:ss","yyyy/M/d","yyyy/MM/dd"};
        if(!DateTime.TryParseExact(input,formats,CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))
            throw new ArgumentException("日期格式仅支持 yyyy-MM-dd 或 yyyy-MM-dd HH:mm:ss。");
        return parsed.Date;
    }

    private static DateTime? ParseMonth(string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return null;
        var input=value.Trim();
        if(DateTime.TryParseExact(input,new[]{"yyyy-MM","yyyy-MM-dd"},CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))
            return new DateTime(parsed.Year,parsed.Month,1);
        throw new ArgumentException("月份格式仅支持 yyyy-MM 或 yyyy-MM-dd。");
    }

    private static void AddOrganizationPrefix(ICollection<string> where,IDictionary<string,object?> parameters,string departmentIdColumn,string? orgId,string? orgCode)
    {
        if(!string.IsNullOrWhiteSpace(orgId))
        {
            where.Add(departmentIdColumn+"=@orgId");
            parameters["@orgId"]=orgId.Trim();
        }
        if(!string.IsNullOrWhiteSpace(orgCode))
        {
            where.Add("EXISTS (SELECT 1 FROM sys_dept scope_dept WHERE scope_dept.dept_id="+departmentIdColumn+
                " AND scope_dept.del_flag='0' AND scope_dept.sub_code LIKE CONCAT(@orgCode,'%'))");
            parameters["@orgCode"]=orgCode.Trim();
        }
    }

    private static void AddExact(ICollection<string> where,IDictionary<string,object?> parameters,string column,string name,string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        where.Add(column+"=@"+name);
        parameters["@"+name]=value.Trim();
    }

    private static void AddLike(ICollection<string> where,IDictionary<string,object?> parameters,string column,string name,string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        where.Add(column+" LIKE CONCAT('%',@"+name+",'%')");
        parameters["@"+name]=value.Trim();
    }

    private static void AddParameters(DbCommand command,IReadOnlyDictionary<string,object?> values)
    {
        foreach(var (name,value) in values)AddParameter(command,name,value??DBNull.Value);
    }

    private static void AddParameter(DbCommand command,string name,object value)
    {
        var parameter=command.CreateParameter();
        parameter.ParameterName=name;
        parameter.Value=value;
        command.Parameters.Add(parameter);
    }

    private static string? ReadString(DbDataReader reader,string name)=>reader[name] is DBNull?null:Convert.ToString(reader[name],CultureInfo.InvariantCulture);
    private static decimal ReadDecimal(DbDataReader reader,string name)=>reader[name] is DBNull?0m:Convert.ToDecimal(reader[name],CultureInfo.InvariantCulture);
    private static int ReadInt(DbDataReader reader,string name)=>reader[name] is DBNull?0:Convert.ToInt32(reader[name],CultureInfo.InvariantCulture);
    private static DateTime? ReadDate(DbDataReader reader,string name)=>reader[name] is DBNull?null:Convert.ToDateTime(reader[name],CultureInfo.InvariantCulture);

    private sealed class PcCarAccumulator(string orgId,string? orgName)
    {
        private readonly Dictionary<string,(int Number,decimal Amount)> _types=new(StringComparer.Ordinal);
        public void Add(string? type,int number,decimal amount)
        {
            if(string.IsNullOrWhiteSpace(type))return;
            var current=_types.GetValueOrDefault(type);
            _types[type]=(current.Number+number,current.Amount+amount);
        }
        public PcCarStatistics Build()
        {
            var row=new PcCarStatistics{OrgId=orgId,OrgName=orgName};
            Set("10",_types.GetValueOrDefault("10"), (n,a)=>(row.EscapedType10Num=n,row.EscapedType10Amount=a));
            Set("20",_types.GetValueOrDefault("20"), (n,a)=>(row.EscapedType20Num=n,row.EscapedType20Amount=a));
            Set("30",_types.GetValueOrDefault("30"), (n,a)=>(row.EscapedType30Num=n,row.EscapedType30Amount=a));
            Set("40",_types.GetValueOrDefault("40"), (n,a)=>(row.EscapedType40Num=n,row.EscapedType40Amount=a));
            Set("50",_types.GetValueOrDefault("50"), (n,a)=>(row.EscapedType50Num=n,row.EscapedType50Amount=a));
            Set("60",_types.GetValueOrDefault("60"), (n,a)=>(row.EscapedType60Num=n,row.EscapedType60Amount=a));
            row.TotalNum=row.EscapedType10Num+row.EscapedType20Num+row.EscapedType30Num+row.EscapedType40Num+row.EscapedType50Num+row.EscapedType60Num;
            row.TotalAmount=row.EscapedType10Amount+row.EscapedType20Amount+row.EscapedType30Amount+row.EscapedType40Amount+row.EscapedType50Amount+row.EscapedType60Amount;
            return row;
        }
        private static void Set(string key,(int Number,decimal Amount) value,Func<int,decimal,(int,decimal)> set)=>set(value.Number,value.Amount);
    }
}