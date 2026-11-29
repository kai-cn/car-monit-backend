using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>使用参数化 ADO.NET 实现异常流水数据访问及车档汇总维护。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
/// <remarks>重叠检查、流水写入和 car_info 逃费汇总更新在一个 SERIALIZABLE 事务中完成。</remarks>
public sealed class CarExceptRecordRepository(IDbConnectionFactory connectionFactory) : ICarExceptRecordRepository
{
    private const string Columns = """
        t.id,t.car_id,t.car_no,t.car_type,t.car_vehicle,t.car_num,t.pass_type,
        t.in_station_id,t.in_station,t.in_time,t.out_station_id,t.out_station,t.out_time,
        t.total_amount,t.charge_amount,t.dif_amount,t.escaped_type,t.confirm_id,t.remark,
        t.back_col1,t.back_col2,t.status,t.sort,t.eps_id,t.del_flag,t.create_by,
        t.create_time,t.update_by,t.update_time,t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarExceptRecord>> QueryAsync(
        CarExceptRecordQuery query,bool organizationMode=false,CancellationToken cancellationToken=default)
    {
        var parts=CarExceptRecordSqlBuilder.Build(query,organizationMode);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText=$"""
            SELECT {Columns},CONCAT(sd.dept_name,' ',su.nick_name) AS create_info
            {parts.FromSql} {parts.WhereSql} {parts.OrderBySql}
            """;
        Add(command,parts.Parameters);
        return await ReadRowsAsync(command,cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarExceptRecord> Rows,long Total)> QueryPageAsync(
        CarExceptRecordQuery query,int pageNum,int pageSize,bool organizationMode=false,CancellationToken cancellationToken=default)
    {
        var parts=CarExceptRecordSqlBuilder.Build(query,organizationMode);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var count=db.CreateCommand();
        count.CommandText=$"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        Add(count,parts.Parameters);
        var total=Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0L,CultureInfo.InvariantCulture);
        var size=Math.Clamp(pageSize,1,200);
        await using var command=db.CreateCommand();
        command.CommandText=$"""
            SELECT {Columns},CONCAT(sd.dept_name,' ',su.nick_name) AS create_info
            {parts.FromSql} {parts.WhereSql} {parts.OrderBySql}
            LIMIT @pageSize OFFSET @offset
            """;
        Add(command,parts.Parameters);
        Add(command,"@pageSize",size);
        Add(command,"@offset",checked((long)(Math.Max(1,pageNum)-1)*size));
        return (await ReadRowsAsync(command,cancellationToken).ConfigureAwait(false),total);
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecord?> FindByIdAsync(string id,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText=$"SELECT {Columns} FROM car_except_record t WHERE t.id=@id LIMIT 1";
        Add(command,"@id",id);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)?Map(reader):null;
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecordCount?> CountByPlateAsync(
        string carNo,string? status,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carNo);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText="""
            SELECT car_no,COUNT(1) AS except_num,
                   ROUND(SUM(IFNULL(dif_amount,0)),2) AS except_amount,
                   ROUND(SUM(IFNULL(total_amount,0)),2) AS total_amount,
                   ROUND(SUM(IFNULL(charge_amount,0)),2) AS charge_amount
            FROM car_except_record
            WHERE del_flag='0' AND car_no=@carNo
            """ + (string.IsNullOrWhiteSpace(status) ? "" : " AND status=@status") + " GROUP BY car_no";
        Add(command,"@carNo",carNo);
        if(!string.IsNullOrWhiteSpace(status)) Add(command,"@status",status.Trim());
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))return null;
        return new CarExceptRecordCount(
            Convert.ToString(reader["car_no"],CultureInfo.InvariantCulture)??carNo,
            Convert.ToInt32(reader["except_num"],CultureInfo.InvariantCulture),
            Convert.ToDecimal(reader["except_amount"],CultureInfo.InvariantCulture),
            Convert.ToDecimal(reader["total_amount"],CultureInfo.InvariantCulture),
            Convert.ToDecimal(reader["charge_amount"],CultureInfo.InvariantCulture));
    }

    /// <inheritdoc/>
    public async Task<string?> FindConfirmIdAsync(string exceptRecordId,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exceptRecordId);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText="""
            SELECT id FROM car_confim_free
            WHERE del_flag='0' AND FIND_IN_SET(@exceptId,except_ids)>0
            ORDER BY create_time,id LIMIT 1
            """;
        Add(command,"@exceptId",exceptRecordId);
        var value=await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return value is null or DBNull?null:Convert.ToString(value,CultureInfo.InvariantCulture);
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken).ConfigureAwait(false);
        try
        {
            var now=ChinaNow();
            string? previousCarNo=null;
            if(!string.IsNullOrWhiteSpace(item.Id))
            {
                await using var current=db.CreateCommand();
                current.Transaction=tx;
                current.CommandText="SELECT car_no FROM car_except_record WHERE id=@id AND del_flag='0' FOR UPDATE";
                Add(current,"@id",item.Id);
                var existing=await current.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                if(existing is null or DBNull)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.NotFound,item.Id);
                }
                previousCarNo=Convert.ToString(existing,CultureInfo.InvariantCulture);
            }

            if(item.InTime.HasValue&&item.OutTime.HasValue&&!string.IsNullOrWhiteSpace(item.CarNo))
            {
                await using var overlap=db.CreateCommand();
                overlap.Transaction=tx;
                overlap.CommandText="""
                    SELECT COUNT(1) FROM car_except_record
                    WHERE del_flag='0' AND car_no=@carNo
                      AND out_time >= @inTime AND in_time <= @outTime
                    """+(string.IsNullOrWhiteSpace(item.Id)?"":" AND id<>@id");
                Add(overlap,"@carNo",item.CarNo.Trim());
                Add(overlap,"@inTime",item.InTime.Value);
                Add(overlap,"@outTime",item.OutTime.Value);
                if(!string.IsNullOrWhiteSpace(item.Id))Add(overlap,"@id",item.Id);
                var conflicts=Convert.ToInt32(await overlap.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0,CultureInfo.InvariantCulture);
                if(conflicts>0)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.TimeOverlap,item.Id);
                }
            }

            if(string.IsNullOrWhiteSpace(item.Id))
            {
                item.Id=Guid.NewGuid().ToString("N");
                item.Status="0";
                item.DelFlag="0";
                item.CreateBy=userId;
                item.CreateTime=now;
                item.UpdateBy=userId;
                item.UpdateTime=now;
                item.EpsId=epsId;
                item.TenantId=tenantId;
                var values=Values(item,includeAudit:true);
                var columns=values.Keys.ToArray();
                await using var insert=db.CreateCommand();
                insert.Transaction=tx;
                insert.CommandText=$"INSERT INTO car_except_record ({string.Join(",",columns)}) VALUES ({string.Join(",",columns.Select(x=>"@"+x))})";
                Add(insert,values);
                await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                item.UpdateBy=userId;
                item.UpdateTime=now;
                var values=Values(item,includeAudit:false);
                values["update_by"]=userId;
                values["update_time"]=now;
                await using var update=db.CreateCommand();
                update.Transaction=tx;
                update.CommandText=$"UPDATE car_except_record SET {string.Join(",",values.Keys.Select(x=>$"{x}=@{x}"))} WHERE id=@id AND del_flag='0'";
                Add(update,values);
                Add(update,"@id",item.Id);
                await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            if(!string.IsNullOrWhiteSpace(previousCarNo)&&!string.Equals(previousCarNo,item.CarNo,StringComparison.Ordinal))
                await RefreshVehicleSummaryAsync(db,tx,previousCarNo,cancellationToken).ConfigureAwait(false);
            if(!string.IsNullOrWhiteSpace(item.CarNo))
                await RefreshVehicleSummaryAsync(db,tx,item.CarNo.Trim(),cancellationToken).ConfigureAwait(false);

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarExceptRecordSaveResult(CarExceptRecordSaveStatus.Saved,item.Id);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<CarExceptRecordDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(normalized.Length==0)return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.Deleted,0);
        if(normalized.Length>500)throw new ArgumentOutOfRangeException(nameof(ids),"单次最多处理 500 条异常流水。");

        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken).ConfigureAwait(false);
        try
        {
            var idNames=CreateListParameters(db,null,normalized,"@id");
            await using var read=db.CreateCommand();
            read.Transaction=tx;
            read.CommandText=$"SELECT id,car_no FROM car_except_record WHERE del_flag='0' AND id IN ({string.Join(",",idNames)}) FOR UPDATE";
            // Parameters are recreated because DbCommand owns its parameters independently.
            for(var i=0;i<normalized.Length;i++)Add(read,$"@id{i}",normalized[i]);
            var oldRows=new List<(string Id,string? CarNo)>();
            await using(var reader=await read.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
            {
                while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    oldRows.Add((Convert.ToString(reader["id"],CultureInfo.InvariantCulture)??"",reader["car_no"] is DBNull?null:Convert.ToString(reader["car_no"],CultureInfo.InvariantCulture)));
            }

            if(oldRows.Count==0)
            {
                await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.Deleted,0);
            }

            await using var confirm=db.CreateCommand();
            confirm.Transaction=tx;
            var confirmTerms=new List<string>();
            for(var i=0;i<oldRows.Count;i++)
            {
                var name=$"@confirmId{i}";
                confirmTerms.Add($"FIND_IN_SET({name},except_ids)>0");
                Add(confirm,name,oldRows[i].Id);
            }
            confirm.CommandText=$"SELECT id FROM car_confim_free WHERE del_flag='0' AND ({string.Join(" OR ",confirmTerms)}) LIMIT 1 FOR UPDATE";
            var linked=await confirm.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if(linked is not null and not DBNull)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.HasReplenishment,0);
            }

            await using var update=db.CreateCommand();
            update.Transaction=tx;
            var updateNames=new List<string>();
            for(var i=0;i<oldRows.Count;i++)
            {
                var name=$"@deleteId{i}";
                updateNames.Add(name);
                Add(update,name,oldRows[i].Id);
            }
            Add(update,"@now",ChinaNow());
            update.CommandText=$"UPDATE car_except_record SET del_flag='1',update_time=@now WHERE del_flag='0' AND id IN ({string.Join(",",updateNames)})";
            var affected=await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            foreach(var carNo in oldRows.Select(x=>x.CarNo).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal))
                await RefreshVehicleSummaryAsync(db,tx,carNo!,cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus.Deleted,affected);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> DeleteByCarIdAsync(string carId,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carId);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.ReadCommitted,cancellationToken).ConfigureAwait(false);
        try
        {
            await using var query=db.CreateCommand();
            query.Transaction=tx;
            query.CommandText="SELECT DISTINCT car_no FROM car_except_record WHERE car_id=@carId";
            Add(query,"@carId",carId);
            var carNos=new List<string>();
            await using(var reader=await query.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
                while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    if(reader["car_no"] is not DBNull)carNos.Add(Convert.ToString(reader["car_no"],CultureInfo.InvariantCulture)??"");

            await using var delete=db.CreateCommand();
            delete.Transaction=tx;
            delete.CommandText="DELETE FROM car_except_record WHERE car_id=@carId";
            Add(delete,"@carId",carId);
            var affected=await delete.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            foreach(var carNo in carNos.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal))
                await RefreshVehicleSummaryAsync(db,tx,carNo,cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return affected;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> UpdateStatusAsync(
        IReadOnlyList<string> ids,string status,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentException.ThrowIfNullOrWhiteSpace(status);
        if(status.Length>10)throw new ArgumentException("补缴状态长度不能超过 10 个字符。",nameof(status));
        var normalized=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(normalized.Length==0)return 0;
        if(normalized.Length>500)throw new ArgumentOutOfRangeException(nameof(ids));
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var names=new List<string>();
        for(var i=0;i<normalized.Length;i++)
        {
            var name=$"@id{i}";names.Add(name);Add(command,name,normalized[i]);
        }
        Add(command,"@status",status);
        command.CommandText=$"UPDATE car_except_record SET status=@status WHERE id IN ({string.Join(",",names)})";
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task RefreshVehicleSummaryAsync(
        DbConnection db,DbTransaction tx,string carNo,CancellationToken cancellationToken)
    {
        await using var query=db.CreateCommand();
        query.Transaction=tx;
        query.CommandText="""
            SELECT COUNT(1),GROUP_CONCAT(DISTINCT escaped_type ORDER BY escaped_type SEPARATOR ','),
                   ROUND(SUM(IFNULL(dif_amount,0)),2)
            FROM car_except_record WHERE del_flag='0' AND car_no=@carNo
            """;
        Add(query,"@carNo",carNo);
        string? types=null;
        decimal amount=0;
        long count;
        await using(var reader=await query.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            count=Convert.ToInt64(reader.GetValue(0),CultureInfo.InvariantCulture);
            types=reader.IsDBNull(1)?null:Convert.ToString(reader.GetValue(1),CultureInfo.InvariantCulture);
            amount=reader.IsDBNull(2)?0m:Convert.ToDecimal(reader.GetValue(2),CultureInfo.InvariantCulture);
        }

        await using var update=db.CreateCommand();
        update.Transaction=tx;
        update.CommandText="""
            UPDATE car_info
            SET escaped_type=@escapedType,escaped_amount=@escapedAmount
            WHERE del_flag='0' AND car_no=@carNo
            """;
        Add(update,"@escapedType",count==0?DBNull.Value:types??(object)DBNull.Value);
        Add(update,"@escapedAmount",amount);
        Add(update,"@carNo",carNo);
        await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string,object?> Values(CarExceptRecord item,bool includeAudit)
    {
        var values=new Dictionary<string,object?>(StringComparer.Ordinal)
        {
            ["car_id"]=item.CarId,["car_no"]=item.CarNo,["car_type"]=item.CarType,["car_vehicle"]=item.CarVehicle,
            ["car_num"]=item.CarNum,["pass_type"]=item.PassType,["in_station_id"]=item.InStationId,
            ["in_station"]=item.InStation,["in_time"]=item.InTime,["out_station_id"]=item.OutStationId,
            ["out_station"]=item.OutStation,["out_time"]=item.OutTime,["total_amount"]=item.TotalAmount,
            ["charge_amount"]=item.ChargeAmount,["dif_amount"]=item.DifAmount,["escaped_type"]=item.EscapedType,
            ["confirm_id"]=item.ConfirmId,["remark"]=item.Remark,["back_col1"]=item.BackCol1,
            ["back_col2"]=item.BackCol2,["status"]=item.Status,["sort"]=item.Sort,
            ["eps_id"]=item.EpsId,["del_flag"]=item.DelFlag,["create_by"]=item.CreateBy,
            ["create_time"]=item.CreateTime,["update_by"]=item.UpdateBy,["update_time"]=item.UpdateTime,
            ["tenant_id"]=item.TenantId
        };
        foreach(var key in values.Where(x=>x.Value is null).Select(x=>x.Key).ToArray())values.Remove(key);
        if(!includeAudit)
        {
            values.Remove("del_flag");values.Remove("create_by");values.Remove("create_time");
            values.Remove("eps_id");values.Remove("tenant_id");
        }
        return values;
    }

    private static async Task<IReadOnlyList<CarExceptRecord>> ReadRowsAsync(DbCommand command,CancellationToken cancellationToken)
    {
        var result=new List<CarExceptRecord>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))result.Add(Map(reader));
        return result;
    }

    private static CarExceptRecord Map(DbDataReader r)=>new()
    {
        Id=S(r,"id"),CarId=S(r,"car_id"),CarNo=S(r,"car_no"),CarType=S(r,"car_type"),CarVehicle=S(r,"car_vehicle"),
        CarNum=I(r,"car_num"),PassType=S(r,"pass_type"),InStationId=S(r,"in_station_id"),InStation=S(r,"in_station"),
        InTime=DT(r,"in_time"),OutStationId=S(r,"out_station_id"),OutStation=S(r,"out_station"),OutTime=DT(r,"out_time"),
        TotalAmount=Dec(r,"total_amount"),ChargeAmount=Dec(r,"charge_amount"),DifAmount=Dec(r,"dif_amount"),
        EscapedType=S(r,"escaped_type"),ConfirmId=SO(r,"confirm_id"),Remark=S(r,"remark"),BackCol1=S(r,"back_col1"),
        BackCol2=S(r,"back_col2"),Status=S(r,"status"),Sort=I(r,"sort"),EpsId=L(r,"eps_id"),DelFlag=S(r,"del_flag"),
        CreateBy=L(r,"create_by"),CreateTime=DT(r,"create_time"),UpdateBy=L(r,"update_by"),UpdateTime=DT(r,"update_time"),
        TenantId=L(r,"tenant_id"),CreateInfo=SO(r,"create_info")
    };

    private static string? S(DbDataReader r,string n)=>SO(r,n)??"";
    private static string? SO(DbDataReader r,string n)
    {
        try{var i=r.GetOrdinal(n);return r.IsDBNull(i)?null:Convert.ToString(r.GetValue(i),CultureInfo.InvariantCulture);}
        catch(IndexOutOfRangeException){return null;}
    }
    private static int? I(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToInt32(r[n],CultureInfo.InvariantCulture);
    private static long? L(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToInt64(r[n],CultureInfo.InvariantCulture);
    private static DateTime? DT(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToDateTime(r[n],CultureInfo.InvariantCulture);
    private static decimal? Dec(DbDataReader r,string n)=>r[n] is DBNull?null:Convert.ToDecimal(r[n],CultureInfo.InvariantCulture);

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
