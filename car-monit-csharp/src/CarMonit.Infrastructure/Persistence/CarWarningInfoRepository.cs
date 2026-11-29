using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>通过参数化 ADO.NET SQL 持久化预警车辆记录。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
/// <remarks>列表不读取 mediumtext 的 track_josn，详情查询才加载该列以控制列表 I/O。</remarks>
public sealed class CarWarningInfoRepository(IDbConnectionFactory connectionFactory) : ICarWarningInfoRepository
{
    private const string Columns = """
        t.id,t.car_id,t.car_no,t.car_type,t.car_vehicle,t.car_num,t.in_station_id,t.in_station,
        t.in_time,t.gantry_station_id,t.gantryt_station,t.gantry_time,t.file_ids,t.next_pass_time,
        t.next_pass_type,t.next_pass_address,t.next_pass_longitude,t.next_pass_latitude,t.road_code,
        t.road_name,t.section_code,t.section_name,t.back_col1,t.back_col2,t.status,t.sort,t.eps_id,
        t.del_flag,t.create_by,t.create_time,t.update_by,t.update_time,t.tenant_id,t.track_id,t.track_names
        """;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> QueryAsync(CarWarningInfoQuery query,CancellationToken cancellationToken=default)
    {
        var parts=CarWarningInfoSqlBuilder.Build(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd=db.CreateCommand();
        cmd.CommandText=$"""
            SELECT {Columns},c.escaped_type AS escaped_type,c.escaped_amount AS escaped_amount,c.plate_color AS plate_color
            {parts.FromSql} {parts.WhereSql} ORDER BY t.gantry_time DESC,t.id
            """;
        Add(cmd,parts.Parameters);
        return await ReadAsync(cmd,cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarWarningInfo> Rows,long Total)> QueryPageAsync(
        CarWarningInfoQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default)
    {
        var parts=CarWarningInfoSqlBuilder.Build(query);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var count=db.CreateCommand();
        count.CommandText=$"SELECT COUNT(1) {parts.FromSql} {parts.WhereSql}";
        Add(count,parts.Parameters);
        var total=Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0L,CultureInfo.InvariantCulture);
        var size=Math.Clamp(pageSize,1,200);
        await using var cmd=db.CreateCommand();
        cmd.CommandText=$"""
            SELECT {Columns},c.escaped_type AS escaped_type,c.escaped_amount AS escaped_amount,c.plate_color AS plate_color
            {parts.FromSql} {parts.WhereSql} ORDER BY t.gantry_time DESC,t.id
            LIMIT @pageSize OFFSET @offset
            """;
        Add(cmd,parts.Parameters);
        Add(cmd,"@pageSize",size);
        Add(cmd,"@offset",checked((long)(Math.Max(1,pageNum)-1)*size));
        return (await ReadAsync(cmd,cancellationToken).ConfigureAwait(false),total);
    }

    /// <inheritdoc/>
    public async Task<CarWarningInfo?> FindByIdAsync(string id,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd=db.CreateCommand();
        cmd.CommandText=$"""
            SELECT {Columns},t.track_josn,c.escaped_type AS escaped_type,c.escaped_amount AS escaped_amount,c.plate_color AS plate_color
            FROM car_warning_info t LEFT JOIN car_info c ON t.car_id=c.id WHERE t.id=@id LIMIT 1
            """;
        Add(cmd,"@id",id);
        await using var reader=await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)?Map(reader):null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarWarningInfo>> QueryActiveTopAsync(string currentDate,int limit,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentDate);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd=db.CreateCommand();
        cmd.CommandText=$"""
            SELECT {Columns},c.escaped_type AS escaped_type,c.escaped_amount AS escaped_amount
            FROM car_warning_info t
            INNER JOIN car_info c ON c.del_flag='0' AND t.car_id=c.id AND c.status='1'
            WHERE t.del_flag='0' AND t.back_col1=@currentDate
            ORDER BY t.gantry_time DESC,t.id LIMIT @limit
            """;
        Add(cmd,"@currentDate",currentDate);
        Add(cmd,"@limit",Math.Clamp(limit,1,100));
        return await ReadAsync(cmd,cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<string> SaveAsync(CarWarningInfo item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.ReadCommitted,cancellationToken).ConfigureAwait(false);
        try
        {
            var now=ChinaNow();
            if (!string.IsNullOrWhiteSpace(item.Id))
            {
                var values=Values(item);
                values["update_by"]=userId;
                values["update_time"]=now;
                await using var cmd=db.CreateCommand();
                cmd.Transaction=tx;
                cmd.CommandText=$"UPDATE car_warning_info SET {string.Join(",",values.Keys.Select(k=>$"{k}=@{k}"))} WHERE id=@id";
                Add(cmd,values);
                Add(cmd,"@id",item.Id);
                if(await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false)==0)
                    throw new KeyNotFoundException($"预警记录 {item.Id} 不存在。");
            }
            else
            {
                item.Id=Guid.NewGuid().ToString("N");
                item.DelFlag="0";
                item.CreateBy=userId;
                item.CreateTime=now;
                item.UpdateBy=userId;
                item.UpdateTime=now;
                item.EpsId=epsId;
                item.TenantId=tenantId;
                item.Status??="0";
                var values=Values(item);
                var columns=values.Keys.ToArray();
                await using var cmd=db.CreateCommand();
                cmd.Transaction=tx;
                cmd.CommandText=$"INSERT INTO car_warning_info ({string.Join(",",columns)}) VALUES ({string.Join(",",columns.Select(k=>"@"+k))})";
                Add(cmd,values);
                await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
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
        var keys=ids.Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal).ToArray();
        if(keys.Length==0)return 0;
        if(keys.Length>500)throw new ArgumentOutOfRangeException(nameof(ids));
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd=db.CreateCommand();
        var names=ListParameters(cmd,keys,"@id");
        cmd.CommandText=$"UPDATE car_warning_info SET del_flag='1',update_time=@now WHERE del_flag='0' AND id IN ({string.Join(",",names)})";
        Add(cmd,"@now",ChinaNow());
        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> HardDeleteByTrackIdsAsync(IReadOnlyList<string> trackIds,CancellationToken cancellationToken=default)
    {
        var keys=trackIds.Where(v=>!string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal).ToArray();
        if(keys.Length==0)return 0;
        if(keys.Length>500)throw new ArgumentOutOfRangeException(nameof(trackIds));
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var cmd=db.CreateCommand();
        var names=ListParameters(cmd,keys,"@trackId");
        cmd.CommandText=$"DELETE FROM car_warning_info WHERE track_id IN ({string.Join(",",names)})";
        return await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Dictionary<string,object?> Values(CarWarningInfo x)
    {
        var v=new Dictionary<string,object?>(StringComparer.Ordinal)
        {
            ["car_id"]=x.CarId,["car_no"]=x.CarNo,["car_type"]=x.CarType,["car_vehicle"]=x.CarVehicle,
            ["car_num"]=x.CarNum,["in_station_id"]=x.InStationId,["in_station"]=x.InStation,["in_time"]=x.InTime,
            ["gantry_station_id"]=x.GantryStationId,["gantryt_station"]=x.GantrytStation,["gantry_time"]=x.GantryTime,
            ["file_ids"]=x.FileIds,["next_pass_time"]=x.NextPassTime,["next_pass_type"]=x.NextPassType,
            ["next_pass_address"]=x.NextPassAddress,["next_pass_longitude"]=x.NextPassLongitude,["next_pass_latitude"]=x.NextPassLatitude,
            ["road_code"]=x.RoadCode,["road_name"]=x.RoadName,["section_code"]=x.SectionCode,["section_name"]=x.SectionName,
            ["track_id"]=x.TrackId,["track_josn"]=x.TrackJosn,["track_names"]=x.TrackNames,
            ["back_col1"]=x.BackCol1,["back_col2"]=x.BackCol2,["status"]=x.Status,["sort"]=x.Sort,
            ["eps_id"]=x.EpsId,["del_flag"]=x.DelFlag,["create_by"]=x.CreateBy,["create_time"]=x.CreateTime,
            ["update_by"]=x.UpdateBy,["update_time"]=x.UpdateTime,["tenant_id"]=x.TenantId
        };
        foreach(var key in v.Where(kv=>kv.Value is null).Select(kv=>kv.Key).ToArray())v.Remove(key);
        return v;
    }

    private static async Task<IReadOnlyList<CarWarningInfo>> ReadAsync(DbCommand cmd,CancellationToken ct)
    {
        var list=new List<CarWarningInfo>();
        await using var r=await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while(await r.ReadAsync(ct).ConfigureAwait(false))list.Add(Map(r));
        return list;
    }

    private static CarWarningInfo Map(DbDataReader r)=>new()
    {
        Id=S(r,"id"),CarId=S(r,"car_id"),CarNo=S(r,"car_no"),CarType=S(r,"car_type"),CarVehicle=S(r,"car_vehicle"),
        CarNum=I(r,"car_num"),InStationId=S(r,"in_station_id"),InStation=S(r,"in_station"),InTime=DT(r,"in_time"),
        GantryStationId=S(r,"gantry_station_id"),GantrytStation=S(r,"gantryt_station"),GantryTime=DT(r,"gantry_time"),
        FileIds=S(r,"file_ids"),NextPassTime=DT(r,"next_pass_time"),NextPassType=S(r,"next_pass_type"),
        NextPassAddress=S(r,"next_pass_address"),NextPassLongitude=S(r,"next_pass_longitude"),NextPassLatitude=S(r,"next_pass_latitude"),
        RoadCode=S(r,"road_code"),RoadName=S(r,"road_name"),SectionCode=S(r,"section_code"),SectionName=S(r,"section_name"),
        TrackId=S(r,"track_id"),TrackNames=S(r,"track_names"),TrackJosn=SO(r,"track_josn"),BackCol1=S(r,"back_col1"),
        BackCol2=S(r,"back_col2"),Status=S(r,"status"),Sort=I(r,"sort"),EpsId=L(r,"eps_id"),DelFlag=S(r,"del_flag"),
        CreateBy=L(r,"create_by"),CreateTime=DT(r,"create_time"),UpdateBy=L(r,"update_by"),UpdateTime=DT(r,"update_time"),
        TenantId=L(r,"tenant_id"),EscapedType=SO(r,"escaped_type"),EscapedAmount=Dec(r,"escaped_amount"),PlateColor=SO(r,"plate_color")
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
    private static IReadOnlyList<string> ListParameters(DbCommand c,IReadOnlyList<string> values,string prefix)
    {
        var names=new List<string>(values.Count);
        for(var i=0;i<values.Count;i++){var name=$"{prefix}{i}";names.Add(name);Add(c,name,values[i]);}
        return names;
    }
    private static DateTime ChinaNow()
    {
        TimeZoneInfo zone;
        try{zone=TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");}
        catch(TimeZoneNotFoundException){zone=TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");}
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,zone).DateTime;
    }
    private static void Add(DbCommand c,IReadOnlyDictionary<string,object?> values)
    {
        foreach(var (k,v) in values)Add(c,k,v??DBNull.Value);
    }
    private static void Add(DbCommand c,string name,object value)
    {
        var p=c.CreateParameter();p.ParameterName=name;p.Value=value;c.Parameters.Add(p);
    }
}
