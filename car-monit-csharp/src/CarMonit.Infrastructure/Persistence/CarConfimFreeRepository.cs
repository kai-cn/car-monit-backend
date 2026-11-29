using System.Data;
using System.Data.Common;
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>实现 car_confim_free 确认补缴主单及相关异常状态的原子持久化。</summary>
/// <param name="connectionFactory">后台 MySQL 连接工厂。</param>
/// <remarks>
/// 确认单保存和删除均在 SERIALIZABLE 事务内锁定关联异常流水。
/// 保存时防止重复补缴、校验内部拆分金额，并同步 car_aduit_free、car_except_record、car_suspicious。
/// </remarks>
public sealed class CarConfimFreeRepository(IDbConnectionFactory connectionFactory) : ICarConfimFreeRepository
{
    private const string Columns = """
        t.id,t.car_id,t.car_no,t.car_type,t.car_vehicle,t.link_name,t.link_phone,
        t.org_id,sd.dept_name AS org_name,t.user_ids,t.user_names,t.amount,t.aduit_amount,
        t.except_ids,t.escaped_types,t.back_col1,t.back_col2,t.remark,t.status,t.sort,
        t.eps_id,t.del_flag,t.create_by,t.create_time,t.update_by,t.update_time,t.tenant_id
        """;

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default)
    {
        var parts=CarConfimFreeSqlBuilder.Build(query);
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
    public async Task<CarConfimFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText=$"""
            SELECT {Columns}
            FROM car_confim_free t LEFT JOIN sys_dept sd ON sd.dept_id=t.org_id
            WHERE t.id=@id LIMIT 1
            """;
        Add(command,"@id",id);
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)?Map(reader):null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CarConfimFree>> FindByExceptionIdsAsync(
        IReadOnlyList<string> exceptionIds,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(exceptionIds);
        var ids=NormalizeIds(exceptionIds,50);
        if(ids.Length==0)return [];
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        var terms=new List<string>();
        for(var i=0;i<ids.Length;i++)
        {
            var name=$"@exceptionId{i}";
            terms.Add($"FIND_IN_SET({name},t.except_ids)>0");
            Add(command,name,ids[i]);
        }
        command.CommandText=$"""
            SELECT {Columns}
            FROM car_confim_free t LEFT JOIN sys_dept sd ON sd.dept_id=t.org_id
            WHERE t.del_flag='0' AND ({string.Join(" OR ",terms)})
            ORDER BY t.create_time DESC,t.id
            """;
        return await ReadRowsAsync(command,cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<CarConfimFreeCount?> CountByPlateAsync(
        string carNo,string? status,CancellationToken cancellationToken=default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(carNo);
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var command=db.CreateCommand();
        command.CommandText="""
            SELECT car_no,COUNT(1) AS confirm_num,
                   ROUND(SUM(IFNULL(amount,0)+IFNULL(aduit_amount,0)),2) AS confirm_amount
            FROM car_confim_free
            WHERE del_flag='0' AND car_no=@carNo
            """+(string.IsNullOrWhiteSpace(status)?"":" AND status=@status")+" GROUP BY car_no";
        Add(command,"@carNo",carNo);
        if(!string.IsNullOrWhiteSpace(status))Add(command,"@status",status.Trim());
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))return null;
        return new CarConfimFreeCount(
            Convert.ToString(reader["car_no"],CultureInfo.InvariantCulture)??carNo,
            Convert.ToInt32(reader["confirm_num"],CultureInfo.InvariantCulture),
            Convert.ToDecimal(reader["confirm_amount"],CultureInfo.InvariantCulture));
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryConcernedPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var where=new List<string>
        {
            "c.del_flag='0'",
            "IFNULL(e.count_num,0)>0",
            "IFNULL(e.open_num,0)=0"
        };
        var parameters=new Dictionary<string,object?>(StringComparer.Ordinal);
        AddLike(where,parameters,"c.car_no","carNoQuery",query.CarNoQuery);
        Exact(where,parameters,"c.car_type","carType",query.CarType);
        Exact(where,parameters,"c.car_vehicle","carVehicle",query.CarVehicle);
        Exact(where,parameters,"c.eps_id","epsId",query.EpsId);
        var from="""
            FROM car_info c
            INNER JOIN (
                SELECT car_no,COUNT(1) AS count_num,
                       SUM(CASE WHEN status='0' THEN 1 ELSE 0 END) AS open_num,
                       GROUP_CONCAT(DISTINCT escaped_type ORDER BY escaped_type SEPARATOR ',') AS escaped_types
                FROM car_except_record WHERE del_flag='0' GROUP BY car_no
            ) e ON e.car_no=c.car_no
            """;
        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var count=db.CreateCommand();
        count.CommandText=$"SELECT COUNT(1) {from} WHERE {string.Join(" AND ",where)}";
        Add(count,parameters);
        var total=Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)??0L,CultureInfo.InvariantCulture);

        var size=Math.Clamp(pageSize,1,200);
        await using var command=db.CreateCommand();
        command.CommandText=$"""
            SELECT c.id AS car_id,c.car_no,c.car_type,c.car_vehicle,
                   c.total_amount,c.charge_amount,c.dif_amount,c.escaped_amount,
                   e.escaped_types,e.count_num AS except_num
            {from}
            WHERE {string.Join(" AND ",where)}
            ORDER BY c.update_time DESC,c.id
            LIMIT @pageSize OFFSET @offset
            """;
        Add(command,parameters);
        Add(command,"@pageSize",size);
        Add(command,"@offset",checked((long)(Math.Max(1,pageNum)-1)*size));
        var rows=new List<CarConfimFree>();
        await using(var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                rows.Add(new CarConfimFree
                {
                    CarId=ReadString(reader,"car_id"),
                    CarNo=ReadString(reader,"car_no"),
                    CarType=ReadString(reader,"car_type"),
                    CarVehicle=ReadString(reader,"car_vehicle"),
                    TotalAmount=ReadDecimal(reader,"total_amount"),
                    ChargeAmount=ReadDecimal(reader,"charge_amount"),
                    DifAmount=ReadDecimal(reader,"dif_amount"),
                    EscapedAmount=ReadDecimal(reader,"escaped_amount")??0m,
                    EscapedTypes=ReadString(reader,"escaped_types"),
                    ConfimFreeNum=ReadInt(reader,"except_num")
                });
            }
        }
        return (rows,total);
    }

    /// <inheritdoc/>
    public async Task<CarConfimFreeSaveResult> SaveAsync(
        CarConfimFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if(userId<=0)throw new ArgumentOutOfRangeException(nameof(userId));
        var exceptIds=NormalizeIds(
            (item.ExceptIds??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),50);
        if(exceptIds.Length==0)
            return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.MissingExceptionRecords,item.Id);

        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken).ConfigureAwait(false);
        try
        {
            var exceptionRows=await LockExceptionRowsAsync(db,tx,exceptIds,cancellationToken).ConfigureAwait(false);
            if(exceptionRows.Count!=exceptIds.Length)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.MissingExceptionRecords,item.Id);
            }

            if(string.IsNullOrWhiteSpace(item.Id))
            {
                var duplicate=await FindDuplicateWithinTransactionAsync(db,tx,exceptIds,cancellationToken).ConfigureAwait(false);
                if(duplicate)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.AlreadyReplenished,null);
                }
            }
            else
            {
                await using var existing=db.CreateCommand();
                existing.Transaction=tx;
                existing.CommandText="SELECT id FROM car_confim_free WHERE id=@id FOR UPDATE";
                Add(existing,"@id",item.Id);
                if(await existing.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)is null)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.NotFound,item.Id);
                }
            }

            var difference=Math.Round(exceptionRows.Sum(x=>x.Difference),2,MidpointRounding.AwayFromZero);
            var aduitList=item.CarAduitFreeList??[];
            var processing=aduitList.Where(x=>x.Amount.HasValue).Sum(x=>x.Amount!.Value);
            if(aduitList.Count>0)item.AduitAmount=processing;
            var entered=item.Amount??0m;
            var aduit=item.AduitAmount??0m;
            var external=string.Equals(item.ComfimFreeType,"waibu",StringComparison.Ordinal);
            if(!external&&Math.Round(entered+aduit,2,MidpointRounding.AwayFromZero)!=difference)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.AmountMismatch,item.Id);
            }

            var escapedTypes=aduitList.Count>0
                ?string.Join(",",exceptionRows.Select(x=>x.EscapedType).Where(x=>!string.IsNullOrWhiteSpace(x)))
                :item.EscapedTypes;
            var now=ChinaNow();
            if(string.IsNullOrWhiteSpace(item.Id))
            {
                item.Id=Guid.NewGuid().ToString("N");
                item.Status=external?"1":"0";
                item.DelFlag="0";
                item.CreateBy=userId;
                item.CreateTime=now;
                item.UpdateBy=userId;
                item.UpdateTime=now;
                item.EpsId=epsId;
                item.TenantId=tenantId;
                item.EscapedTypes=escapedTypes;
                var values=Values(item,includeId:true,includeInsertAudit:true);
                var columns=values.Keys.ToArray();
                await using var insert=db.CreateCommand();
                insert.Transaction=tx;
                insert.CommandText=$"INSERT INTO car_confim_free ({string.Join(",",columns)}) VALUES ({string.Join(",",columns.Select(x=>"@"+x))})";
                Add(insert,values);
                await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                item.UpdateBy=userId;
                item.UpdateTime=now;
                item.EscapedTypes=escapedTypes;
                var values=Values(item,includeId:false,includeInsertAudit:false);
                values["update_by"]=userId;
                values["update_time"]=now;
                await using var update=db.CreateCommand();
                update.Transaction=tx;
                update.CommandText=$"UPDATE car_confim_free SET {string.Join(",",values.Keys.Select(x=>$"{x}=@{x}"))} WHERE id=@id AND del_flag='0'";
                Add(update,values);
                Add(update,"@id",item.Id);
                if(await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false)==0)
                {
                    await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.NotFound,item.Id);
                }
            }

            if(!external&&aduitList.Count>0)
            {
                await using var removeOld=db.CreateCommand();
                removeOld.Transaction=tx;
                removeOld.CommandText="DELETE FROM car_aduit_free WHERE confirm_id=@confirmId";
                Add(removeOld,"@confirmId",item.Id!);
                await removeOld.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                foreach(var child in aduitList)
                {
                    child.Id=Guid.NewGuid().ToString("N");
                    child.ConfirmId=item.Id;
                    // Java's historical service stores carNo in car_id for audit rows; preserve this wire/storage behaviour.
                    child.CarId=item.CarNo;
                    child.CarNo=item.CarNo;
                    child.CarType=item.CarType;
                    child.CarVehicle=item.CarVehicle;
                    child.DelFlag="0";
                    child.Status??="0";
                    child.CreateBy=userId;
                    child.CreateTime=now;
                    child.UpdateBy=userId;
                    child.UpdateTime=now;
                    child.EpsId=epsId;
                    child.TenantId=tenantId;
                    var values=AduitValues(child);
                    var names=values.Keys.ToArray();
                    await using var addChild=db.CreateCommand();
                    addChild.Transaction=tx;
                    addChild.CommandText=$"INSERT INTO car_aduit_free ({string.Join(",",names)}) VALUES ({string.Join(",",names.Select(x=>"@"+x))})";
                    Add(addChild,values);
                    await addChild.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            if(external||aduitList.Count>0)
            {
                await using var updateException=db.CreateCommand();
                updateException.Transaction=tx;
                var ids=AddIdParams(updateException,exceptIds,"@exception");
                updateException.CommandText=$"UPDATE car_except_record SET status='1',confirm_id=@confirmId WHERE id IN ({string.Join(",",ids)})";
                Add(updateException,"@confirmId",item.Id!);
                await updateException.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

                var carIds=exceptionRows.Select(x=>x.CarId).Where(x=>!string.IsNullOrWhiteSpace(x))
                    .Select(x=>x!).Distinct(StringComparer.Ordinal).ToArray();
                if(carIds.Length>0)
                {
                    await using var updateSuspicious=db.CreateCommand();
                    updateSuspicious.Transaction=tx;
                    var carParams=AddIdParams(updateSuspicious,carIds,"@car");
                    updateSuspicious.CommandText=$"UPDATE car_suspicious SET status='1' WHERE id IN ({string.Join(",",carParams)})";
                    await updateSuspicious.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarConfimFreeSaveResult(CarConfimFreeSaveStatus.Saved,item.Id);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    /// <inheritdoc/>
    public async Task<CarConfimFreeDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        var keys=NormalizeIds(ids,50);
        if(keys.Length==0)return new CarConfimFreeDeleteResult(CarConfimFreeDeleteStatus.Deleted,0);
        if(keys.Length>200)throw new ArgumentOutOfRangeException(nameof(ids),"单次最多删除 200 张确认补缴单。");

        await using var db=await connectionFactory.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var tx=await db.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken).ConfigureAwait(false);
        try
        {
            // NOTE: 先无锁读取候选主单，仅用于推导关联异常 ID；后续会在事务内锁定异常行并复核主单关联。
            var candidateParents=new List<(string Id,string ExceptIds)>();
            await using(var candidate=db.CreateCommand())
            {
                candidate.Transaction=tx;
                var names=AddIdParams(candidate,keys,"@candidate");
                candidate.CommandText="SELECT id,except_ids FROM car_confim_free WHERE del_flag='0' AND id IN ("+string.Join(",",names)+") ORDER BY id";
                await using var reader=await candidate.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    candidateParents.Add((ReadString(reader,"id")??"",ReadString(reader,"except_ids")??""));
            }
            if(candidateParents.Count==0)
            {
                await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new CarConfimFreeDeleteResult(CarConfimFreeDeleteStatus.NotFound,0);
            }

            var exceptionIds=candidateParents
                .SelectMany(item=>item.ExceptIds.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if(exceptionIds.Length>500)
                throw new ArgumentOutOfRangeException(nameof(ids),"确认单关联的异常流水总数超过 500，必须拆分删除请求。");

            // NOTE: 保持与确认单 Save、异常流水 Delete 相同的锁顺序：异常流水 -> 确认单。
            var lockedExceptions=exceptionIds.Length==0
                ? new List<LockedExceptionRecord>()
                : await LockExceptionRowsAsync(db,tx,exceptionIds,cancellationToken).ConfigureAwait(false);
            if(lockedExceptions.Count!=exceptionIds.Length)
                throw new InvalidOperationException("确认单关联的异常流水已变更或不存在，请刷新后重试。");

            var parentRows=new List<(string Id,string ExceptIds)>();
            await using(var parentLock=db.CreateCommand())
            {
                parentLock.Transaction=tx;
                var names=AddIdParams(parentLock,keys,"@parent");
                parentLock.CommandText="SELECT id,except_ids FROM car_confim_free WHERE del_flag='0' AND id IN ("+string.Join(",",names)+") ORDER BY id FOR UPDATE";
                await using var reader=await parentLock.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    parentRows.Add((ReadString(reader,"id")??"",ReadString(reader,"except_ids")??""));
            }
            if(parentRows.Count!=candidateParents.Count)
                throw new InvalidOperationException("确认单状态已变化，请刷新后重试。");

            var currentIds=parentRows.SelectMany(item=>item.ExceptIds.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            if(!currentIds.SequenceEqual(exceptionIds,StringComparer.Ordinal))
                throw new InvalidOperationException("确认单关联的异常流水在删除期间发生变化，请刷新后重试。");

            var confirmationIds=parentRows.Select(item=>item.Id).ToArray();
            await using(var deleteAduit=db.CreateCommand())
            {
                deleteAduit.Transaction=tx;
                var names=AddIdParams(deleteAduit,confirmationIds,"@confirm");
                deleteAduit.CommandText="DELETE FROM car_aduit_free WHERE confirm_id IN ("+string.Join(",",names)+")";
                await deleteAduit.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            if(exceptionIds.Length>0)
            {
                await using var reset=db.CreateCommand();
                reset.Transaction=tx;
                var names=AddIdParams(reset,exceptionIds,"@exception");
                reset.CommandText="UPDATE car_except_record SET status='0',confirm_id=NULL WHERE del_flag='0' AND id IN ("+string.Join(",",names)+")";
                await reset.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            await using var soft=db.CreateCommand();
            soft.Transaction=tx;
            var softNames=AddIdParams(soft,confirmationIds,"@soft");
            soft.CommandText="UPDATE car_confim_free SET del_flag='1',update_time=@now WHERE del_flag='0' AND id IN ("+string.Join(",",softNames)+")";
            Add(soft,"@now",ChinaNow());
            var affected=await soft.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new CarConfimFreeDeleteResult(CarConfimFreeDeleteStatus.Deleted,affected);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private static async Task<List<LockedExceptionRecord>> LockExceptionRowsAsync(
        DbConnection db,DbTransaction tx,IReadOnlyList<string> ids,CancellationToken cancellationToken)
    {
        await using var command=db.CreateCommand();
        command.Transaction=tx;
        var names=AddIdParams(command,ids,"@lockException");
        command.CommandText=$"SELECT id,car_id,car_no,dif_amount,escaped_type FROM car_except_record WHERE del_flag='0' AND id IN ({string.Join(",",names)}) FOR UPDATE";
        var result=new List<LockedExceptionRecord>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new LockedExceptionRecord(
                ReadString(reader,"id")??"",
                ReadString(reader,"car_id"),
                ReadString(reader,"car_no"),
                ReadDecimal(reader,"dif_amount")??0m,
                ReadString(reader,"escaped_type")));
        }
        return result;
    }

    private static async Task<bool> FindDuplicateWithinTransactionAsync(
        DbConnection db,DbTransaction tx,IReadOnlyList<string> exceptionIds,CancellationToken cancellationToken)
    {
        await using var command=db.CreateCommand();
        command.Transaction=tx;
        var names=AddIdParams(command,exceptionIds,"@duplicate");
        var terms=names.Select(name=>$"FIND_IN_SET({name},except_ids)>0");
        command.CommandText=$"SELECT id FROM car_confim_free WHERE del_flag='0' AND ({string.Join(" OR ",terms)}) LIMIT 1 FOR UPDATE";
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)is not null;
    }

    private static Dictionary<string,object?> Values(CarConfimFree item,bool includeId,bool includeInsertAudit)
    {
        var values=new Dictionary<string,object?>(StringComparer.Ordinal)
        {
            ["id"]=item.Id,["car_id"]=item.CarId,["car_no"]=item.CarNo,["car_type"]=item.CarType,
            ["car_vehicle"]=item.CarVehicle,["link_name"]=item.LinkName,["link_phone"]=item.LinkPhone,
            ["org_id"]=item.OrgId,["org_name"]=item.OrgName,["user_ids"]=item.UserIds,["user_names"]=item.UserNames,
            ["amount"]=item.Amount,["aduit_amount"]=item.AduitAmount,["except_ids"]=item.ExceptIds,
            ["escaped_types"]=item.EscapedTypes,["back_col1"]=item.BackCol1,["back_col2"]=item.BackCol2,
            ["remark"]=item.Remark,["status"]=item.Status,["sort"]=item.Sort,["eps_id"]=item.EpsId,
            ["del_flag"]=item.DelFlag,["create_by"]=item.CreateBy,["create_time"]=item.CreateTime,
            ["update_by"]=item.UpdateBy,["update_time"]=item.UpdateTime,["tenant_id"]=item.TenantId
        };
        foreach(var key in values.Where(x=>x.Value is null).Select(x=>x.Key).ToArray())values.Remove(key);
        if(!includeId)values.Remove("id");
        if(!includeInsertAudit)
        {
            foreach(var key in new[]{"eps_id","del_flag","create_by","create_time","tenant_id"})values.Remove(key);
        }
        return values;
    }

    private static Dictionary<string,object?> AduitValues(CarMonit.Domain.Replenishments.CarAduitFree item)=>new(StringComparer.Ordinal)
    {
        ["id"]=item.Id??Guid.NewGuid().ToString("N"),["confirm_id"]=item.ConfirmId,["car_id"]=item.CarId,
        ["car_no"]=item.CarNo,["car_type"]=item.CarType,["car_vehicle"]=item.CarVehicle,["org_id"]=item.OrgId,
        ["user_ids"]=item.UserIds,["user_names"]=item.UserNames,["amount"]=item.Amount,["back_col1"]=item.BackCol1,
        ["back_col2"]=item.BackCol2,["remark"]=item.Remark,["status"]=item.Status??"0",["sort"]=item.Sort,
        ["eps_id"]=item.EpsId,["del_flag"]=item.DelFlag??"0",["create_by"]=item.CreateBy,
        ["create_time"]=item.CreateTime,["update_by"]=item.UpdateBy,["update_time"]=item.UpdateTime,["tenant_id"]=item.TenantId
    };

    private static async Task<IReadOnlyList<CarConfimFree>> ReadRowsAsync(DbCommand command,CancellationToken cancellationToken)
    {
        var result=new List<CarConfimFree>();
        await using var reader=await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))result.Add(Map(reader));
        return result;
    }

    private static CarConfimFree Map(DbDataReader r)=>new()
    {
        Id=ReadString(r,"id"),CarId=ReadString(r,"car_id"),CarNo=ReadString(r,"car_no"),
        CarType=ReadString(r,"car_type"),CarVehicle=ReadString(r,"car_vehicle"),LinkName=ReadString(r,"link_name"),
        LinkPhone=ReadString(r,"link_phone"),OrgId=ReadString(r,"org_id"),OrgName=ReadString(r,"org_name"),
        UserIds=ReadString(r,"user_ids"),UserNames=ReadString(r,"user_names"),Amount=ReadDecimal(r,"amount"),
        AduitAmount=ReadDecimal(r,"aduit_amount"),ExceptIds=ReadString(r,"except_ids")??"",
        EscapedTypes=ReadString(r,"escaped_types"),BackCol1=ReadString(r,"back_col1"),BackCol2=ReadString(r,"back_col2"),
        Remark=ReadString(r,"remark"),Status=ReadString(r,"status"),Sort=ReadInt(r,"sort"),EpsId=ReadLong(r,"eps_id"),
        DelFlag=ReadString(r,"del_flag"),CreateBy=ReadLong(r,"create_by"),CreateTime=ReadDate(r,"create_time"),
        UpdateBy=ReadLong(r,"update_by"),UpdateTime=ReadDate(r,"update_time"),TenantId=ReadLong(r,"tenant_id")
    };

    private static string? ReadString(DbDataReader r,string name)=>r[name] is DBNull?null:Convert.ToString(r[name],CultureInfo.InvariantCulture);
    private static decimal? ReadDecimal(DbDataReader r,string name)=>r[name] is DBNull?null:Convert.ToDecimal(r[name],CultureInfo.InvariantCulture);
    private static int? ReadInt(DbDataReader r,string name)=>r[name] is DBNull?null:Convert.ToInt32(r[name],CultureInfo.InvariantCulture);
    private static long? ReadLong(DbDataReader r,string name)=>r[name] is DBNull?null:Convert.ToInt64(r[name],CultureInfo.InvariantCulture);
    private static DateTime? ReadDate(DbDataReader r,string name)=>r[name] is DBNull?null:Convert.ToDateTime(r[name],CultureInfo.InvariantCulture);

    private static void Exact(
        ICollection<string> where,IDictionary<string,object?> parameters,
        string column,string name,object? value)
    {
        if(value is null||value is string text&&string.IsNullOrWhiteSpace(text))return;
        where.Add($"{column}=@{name}");
        parameters[$"@{name}"]=value is string input?input.Trim():value;
    }

    private static void AddLike(
        ICollection<string> where,IDictionary<string,object?> parameters,
        string column,string name,string? value)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        where.Add($"{column} LIKE CONCAT('%',@{name},'%')");
        parameters[$"@{name}"]=value.Trim();
    }

    private static string[] NormalizeIds(IEnumerable<string> ids,int maxLength)
    {
        var values=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(values.Any(x=>x.Length>maxLength))throw new ArgumentException($"ID 不能超过 {maxLength} 个字符。",nameof(ids));
        return values;
    }

    private static IReadOnlyList<string> AddIdParams(DbCommand command,IReadOnlyList<string> values,string prefix)
    {
        var names=new List<string>(values.Count);
        for(var i=0;i<values.Count;i++)
        {
            var name=$"{prefix}{i}";
            names.Add(name);
            Add(command,name,values[i]);
        }
        return names;
    }

    private sealed record LockedExceptionRecord(string Id,string? CarId,string? CarNo,decimal Difference,string? EscapedType);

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
        var p=command.CreateParameter();p.ParameterName=name;p.Value=value;command.Parameters.Add(p);
    }
}
