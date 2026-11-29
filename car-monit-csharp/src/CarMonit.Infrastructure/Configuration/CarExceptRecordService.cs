using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现异常流水查询、时间区间冲突校验及补缴引用保护。</summary>
/// <param name="repository">后台 MySQL 异常流水仓储。</param>
public sealed class CarExceptRecordService(ICarExceptRecordRepository repository) : ICarExceptRecordService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarExceptRecord>> QueryAsync(
        CarExceptRecordQuery query,CancellationToken cancellationToken=default) =>
        repository.QueryAsync(query,false,cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarExceptRecord> Rows,long Total)> QueryPageAsync(
        CarExceptRecordQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.QueryPageAsync(query,pageNum,pageSize,false,cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarExceptRecord> Rows,long Total)> QueryOrganizationPageAsync(
        CarExceptRecordQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.QueryPageAsync(query,pageNum,pageSize,true,cancellationToken);

    /// <inheritdoc/>
    public Task<CarExceptRecord?> FindByIdAsync(string id,CancellationToken cancellationToken=default) =>
        repository.FindByIdAsync(id,cancellationToken);

    /// <inheritdoc/>
    public Task<CarExceptRecordCount?> CountByPlateAsync(
        string carNo,string? status,CancellationToken cancellationToken=default) =>
        repository.CountByPlateAsync(carNo,status,cancellationToken);

    /// <inheritdoc/>
    public async Task<string> GetConfirmIdAsync(string exceptRecordId,CancellationToken cancellationToken=default) =>
        await repository.FindConfirmIdAsync(exceptRecordId,cancellationToken).ConfigureAwait(false) ?? "-1";

    /// <inheritdoc/>
    public Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if(userId<=0)throw new ArgumentOutOfRangeException(nameof(userId));
        if(item.Id?.Length>50)throw new ArgumentException("异常流水 ID 不能超过 50 个字符。",nameof(item.Id));
        if(item.CarId?.Length>50)throw new ArgumentException("车辆 ID 不能超过 50 个字符。",nameof(item.CarId));
        if(item.CarNo?.Length>100)throw new ArgumentException("车牌号不能超过 100 个字符。",nameof(item.CarNo));
        if(item.EscapedType?.Length>50)throw new ArgumentException("逃费类型编码不能超过 50 个字符。",nameof(item.EscapedType));
        if(item.Remark?.Length>1000)throw new ArgumentException("备注不能超过 1000 个字符。",nameof(item.Remark));
        if(item.InTime.HasValue&&item.OutTime.HasValue&&item.InTime>item.OutTime)
            throw new ArgumentException("入口时间不能晚于出口时间。",nameof(item));
        return repository.SaveAsync(item,userId,epsId,tenantId,cancellationToken);
    }

    /// <inheritdoc/>
    public Task<CarExceptRecordDeleteResult> DeleteAsync(
        IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(normalized.Any(x=>x.Length>50))throw new ArgumentException("异常流水 ID 长度不能超过 50 个字符。",nameof(ids));
        return repository.DeleteAsync(normalized,cancellationToken);
    }

    /// <inheritdoc/>
    public Task<int> DeleteByCarIdAsync(string carId,CancellationToken cancellationToken=default) =>
        repository.DeleteByCarIdAsync(carId,cancellationToken);

    /// <inheritdoc/>
    public Task<int> UpdateStatusAsync(
        IReadOnlyList<string> ids,string status,CancellationToken cancellationToken=default) =>
        repository.UpdateStatusAsync(ids,status,cancellationToken);
}
