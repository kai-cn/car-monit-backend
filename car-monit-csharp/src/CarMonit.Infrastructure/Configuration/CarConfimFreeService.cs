using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Replenishments;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现确认补缴单聚合用例，负责装配处理明细和异常流水。</summary>
/// <param name="repository">确认补缴单事务仓储。</param>
/// <param name="aduitRepository">补缴处理明细读取仓储。</param>
/// <param name="exceptRecordService">异常流水查询服务。</param>
public sealed class CarConfimFreeService(
    ICarConfimFreeRepository repository,
    ICarAduitFreeRepository aduitRepository,
    ICarExceptRecordService exceptRecordService) : ICarConfimFreeService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.QueryPageAsync(query,Math.Max(1,pageNum),Math.Clamp(pageSize,1,200),cancellationToken);

    /// <inheritdoc/>
    public async Task<CarConfimFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default)
    {
        var item=await repository.FindByIdAsync(id,cancellationToken).ConfigureAwait(false);
        if(item is null)return null;
        var details=await aduitRepository.QueryPageAsync(
            new CarAduitFreeQuery{ConfirmId=id},1,200,cancellationToken).ConfigureAwait(false);
        item.CarAduitFreeList=details.Rows.ToList();
        var exceptRows=await exceptRecordService.QueryAsync(
            new CarExceptRecordQuery{ExceptIds=item.ExceptIds},cancellationToken).ConfigureAwait(false);
        item.CarExceptRecordList=exceptRows.ToList();
        item.DifAmount=exceptRows.Sum(x=>x.DifAmount??0m);
        item.TotalAmount=exceptRows.Sum(x=>x.TotalAmount??0m);
        item.ChargeAmount=exceptRows.Sum(x=>x.ChargeAmount??0m);
        return item;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CarConfimFree>> FindByExceptionIdsAsync(
        IReadOnlyList<string> exceptionIds,CancellationToken cancellationToken=default) =>
        repository.FindByExceptionIdsAsync(exceptionIds,cancellationToken);

    /// <inheritdoc/>
    public Task<CarConfimFreeCount?> CountByPlateAsync(
        string carNo,string? status,CancellationToken cancellationToken=default) =>
        repository.CountByPlateAsync(carNo,status,cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarConfimFree> Rows,long Total)> QueryConcernedPageAsync(
        CarConfimFree query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.QueryConcernedPageAsync(query,Math.Max(1,pageNum),Math.Clamp(pageSize,1,200),cancellationToken);

    /// <inheritdoc/>
    public Task<CarConfimFreeSaveResult> SaveAsync(
        CarConfimFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        Validate(item,userId);
        item.ExceptIds=string.Join(",",item.ExceptIds.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal));
        return repository.SaveAsync(item,userId,epsId,tenantId,cancellationToken);
    }

    /// <inheritdoc/>
    public Task<CarConfimFreeDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var values=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(values.Length>200)throw new ArgumentOutOfRangeException(nameof(ids),"单次最多删除 200 张确认补缴单。");
        if(values.Any(x=>x.Length>50))throw new ArgumentException("确认单 ID 不能超过 50 个字符。",nameof(ids));
        return repository.DeleteAsync(values,cancellationToken);
    }

    private static void Validate(CarConfimFree item,long userId)
    {
        ArgumentNullException.ThrowIfNull(item);
        if(userId<=0)throw new ArgumentOutOfRangeException(nameof(userId));
        Length(item.Id,50,nameof(item.Id));
        Length(item.CarId,50,nameof(item.CarId));
        Length(item.CarNo,100,nameof(item.CarNo));
        Length(item.CarType,50,nameof(item.CarType));
        Length(item.CarVehicle,50,nameof(item.CarVehicle));
        Length(item.LinkName,50,nameof(item.LinkName));
        Length(item.LinkPhone,50,nameof(item.LinkPhone));
        Length(item.OrgId,100,nameof(item.OrgId));
        Length(item.OrgName,100,nameof(item.OrgName));
        Length(item.EscapedTypes,200,nameof(item.EscapedTypes));
        Length(item.BackCol1,100,nameof(item.BackCol1));
        Length(item.BackCol2,100,nameof(item.BackCol2));
        Length(item.Remark,500,nameof(item.Remark));
        if(item.Amount is < 0m)throw new ArgumentOutOfRangeException(nameof(item.Amount),"录入拆分金额不能为负数。");
        if(item.CarAduitFreeList?.Any(x=>x.Amount is < 0m)==true)
            throw new ArgumentOutOfRangeException(nameof(item.CarAduitFreeList),"处理明细金额不能为负数。");
    }

    private static void Length(string? value,int max,string name)
    {
        if(value?.Length>max)throw new ArgumentException($"字段长度不能超过 {max} 个字符。",name);
    }
}
