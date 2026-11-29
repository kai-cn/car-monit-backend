using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>实现 car_aduit_free 补缴处理明细的参数化 CRUD。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
public sealed class CarAduitFreeRepository(IDbConnectionFactory connectionFactory) : ICarAduitFreeRepository
{
    private const string Columns = """
        t.id,t.confirm_id,t.car_id,t.car_no,t.car_type,t.car_vehicle,t.org_id,
        d.dept_name AS org_name,t.user_ids,t.user_names,t.amount,t.back_col1,
        t.back_col2,t.remark,t.status,t.sort,t.eps_id,t.del_flag,t.create_by,
        t.create_time,t.update_by,t.update_time,t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarAduitFree> Rows,long Total)> QueryPageAsync(
        CarAduitFreeQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default)
    {
        var parts=CarAduitFreeSqlBuilder.Build(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var count=db.CreateCommand();
        count.CommandText=$"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        Add(count,parts.Parameters);
        var total=Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0L,CultureInfo.InvariantCulture);
        var size=Math.Clamp(pageSize,1,200);
        await using var command=db.CreateCommand();
        command.CommandText=$"""
            SELECT {Columns} {parts.FromSql} {parts.WhereSql} {parts.OrderBySql}
            LIMIT @pageSize OFFSET @offset
            """;
        Add(command,parts.Parameters);
        Add(command,"@pageSize",size);
        Add(command,"@offset",checked((long)(Math.Max(1,pageNum)-1)*size));
        return (await ReadRowsAsync(command,cancellationToken).ConfigureAwait(false),total);
    }

    /// <inheritdoc/>
    public async Task<CarAduitFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText=$"SELECT {Columns} FROM car_aduit_free t LEFT JOIN sys_dept d ON d.dept_id=t.org_id WHERE t.id=@id LIMIT 1";
        Add(command,"@id",id);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)?Map(reader):null;
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarAduitFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.ReadCommitted,cancellationToken).ConfigureAwait(false);
        try
        {
            var now=ChinaNow();
            if(string.IsNullOrWhiteSpace(item.Id))
            {
                item.Id=Guid.NewGuid().ToString("N");
                item.Status??="0";
                item.DelFlag="0";
                item.CreateBy=userId;
                item.CreateTime=now;
                item.UpdateBy=userId;
                item.UpdateTime=now;
                item.EpsId=epsId;
                item.TenantId=tenantId;
                var values=Values(item,includeId:true,includeAudit:true);
                var columns=values.Keys.ToArray();
                await using var insert=db.CreateCommand();
                insert.Transaction=tx;
                insert.CommandText=$"INSERT INTO car_aduit_free ({string.Join(",",columns)}) VALUES ({string.Join(",",columns.Select(x=>"@"+x))})";
                Add(insert,values);
                await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                item.UpdateBy=userId;
                item.UpdateTime=now;
                var values=Values(item,includeId:false,includeAudit:false);
                values["update_by"]=userId;
                values["update_time"]=now;
                await using var update=db.CreateCommand();
                update.Transaction=tx;
                update.CommandText=$"UPDATE car_aduit_free SET {string.Join(",",values.Keys.Select(x=>$"{x}=@{x}"))} WHERE id=@id";
                Add(update,values);
                Add(update,"@id",item.Id);
                if(await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false)==0)
                    throw new KeyNotFoundException($"补缴处理明细 {item.Id} 不存在。");
            }
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return item.Id!;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> SoftDeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        var values=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(values.Length==0)return 0;
        if(values.Length>500)throw new ArgumentOutOfRangeException(nameof(ids),"单次最多删除 500 条处理明细。");
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var names=AddIds(command,values,"@id");
        command.CommandText=$"UPDATE car_aduit_free SET del_flag='1',update_time=@now WHERE del_flag='0' AND id IN ({string.Join(",",names)})";
        Add(command,"@now",ChinaNow());
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> HardDeleteByConfirmIdAsync(
        string confirmId,DbTransaction transaction,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmId);
        ArgumentNullException.ThrowIfNull(transaction);
        await using var command=transaction.Connection!.CreateCommand();
        command.Transaction=transaction;
        command.CommandText="DELETE FROM car_aduit_free WHERE confirm_id=@confirmId";
        Add(command,"@confirmId",confirmId);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string,object?> Values(CarAduitFree item,bool includeId,bool includeAudit)
    {
        var values=new Dictionary<string,object?>(StringComparer.Ordinal)
        {
            ["id"]=item.Id,["confirm_id"]=item.ConfirmId,["car_id"]=item.CarId,["car_no"]=item.CarNo,
            ["car_type"]=item.CarType,["car_vehicle"]=item.CarVehicle,["org_id"]=item.OrgId,
            ["user_ids"]=item.UserIds,["user_names"]=item.UserNames,["amount"]=item.Amount,
            ["back_col1"]=item.BackCol1,["back_col2"]=item.BackCol2,["remark"]=item.Remark,
            ["status"]=item.Status,["sort"]=item.Sort,["eps_id"]=item.EpsId,["del_flag"]=item.DelFlag,
            ["create_by"]=item.CreateBy,["create_time"]=item.CreateTime,["update_by"]=item.UpdateBy,
            ["update_time"]=item.UpdateTime,["tenant_id"]=item.TenantId
        };
        foreach(var key in values.Where(x=>x.Value is null).Select(x=>x.Key).ToArray())values.Remove(key);
        if(!includeId)values.Remove("id");
        if(!includeAudit)
        {
            foreach(var key in new[]{"confirm_id","car_id","car_no","car_type","car_vehicle","eps_id","del_flag","create_by","create_time","tenant_id"})
                values.Remove(key);
        }
        return values;
    }

    private static async Task<IReadOnlyList<CarAduitFree>> ReadRowsAsync(DbCommand command,CancellationToken cancellationToken)
    {
        var rows=new List<CarAduitFree>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))rows.Add(Map(reader));
        return rows;
    }

    private static CarAduitFree Map(DbDataReader reader)=>new()
    {
        Id=Str(reader,"id"),ConfirmId=Str(reader,"confirm_id"),CarId=Str(reader,"car_id"),CarNo=Str(reader,"car_no"),
        CarType=Str(reader,"car_type"),CarVehicle=Str(reader,"car_vehicle"),OrgId=Str(reader,"org_id"),
        OrgName=OptionalStr(reader,"org_name"),UserIds=OptionalStr(reader,"user_ids"),UserNames=OptionalStr(reader,"user_names"),
        Amount=Dec(reader,"amount"),BackCol1=OptionalStr(reader,"back_col1"),BackCol2=OptionalStr(reader,"back_col2"),
        Remark=OptionalStr(reader,"remark"),Status=Str(reader,"status"),Sort=Int(reader,"sort"),
        EpsId=Long(reader,"eps_id"),DelFlag=Str(reader,"del_flag"),CreateBy=Long(reader,"create_by"),
        CreateTime=Date(reader,"create_time"),UpdateBy=Long(reader,"update_by"),UpdateTime=Date(reader,"update_time"),
        TenantId=Long(reader,"tenant_id")
    };

    private static string? Str(DbDataReader r,string n)=>OptionalStr(r,n)??"";
    private static string? OptionalStr(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToString(r[n],CultureInfo.InvariantCulture);
    private static decimal? Dec(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToDecimal(r[n],CultureInfo.InvariantCulture);
    private static int? Int(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToInt32(r[n],CultureInfo.InvariantCulture);
    private static long? Long(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToInt64(r[n],CultureInfo.InvariantCulture);
    private static DateTime? Date(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToDateTime(r[n],CultureInfo.InvariantCulture);

    private static IReadOnlyList<string> AddIds(DbCommand command,IReadOnlyList<string> ids,string prefix)
    {
        var names=new List<string>(ids.Count);
        for(var i=0;i<ids.Count;i++){var name=$"{prefix}{i}";names.Add(name);Add(command,name,ids[i]);}
        return names;
    }

    private static DateTime ChinaNow()
    {
        TimeZoneInfo zone;
        try{zone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");}
        catch(TimeZoneNotFoundException){zone=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");}
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,zone).DateTime;
    }

    private static void Add(DbCommand command,IReadOnlyDictionary<string,object?> values)
    {
        foreach(var (key,value) in values)Add(command,key,value??DBNull.Value);
    }
    private static void Add(DbCommand command,string name,object value)
    {
        var parameter=command.CreateParameter();parameter.ParameterName=name;parameter.Value=value;command.Parameters.Add(parameter);
    }
}
