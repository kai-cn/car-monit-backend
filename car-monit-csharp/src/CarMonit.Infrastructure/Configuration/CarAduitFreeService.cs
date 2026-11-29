using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现补缴处理明细独立查询和维护用例。</summary>
/// <param name="repository">后台 MySQL 补缴处理明细仓储。</param>
public sealed class CarAduitFreeService(ICarAduitFreeRepository repository) : ICarAduitFreeService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarAduitFree> Rows,long Total)> QueryPageAsync(
        CarAduitFreeQuery query,int pageNum,int pageSize,CancellationToken cancellationToken=default) =>
        repository.QueryPageAsync(query,Math.Max(1,pageNum),Math.Clamp(pageSize,1,200),cancellationToken);

    /// <inheritdoc/>
    public Task<CarAduitFree?> FindByIdAsync(string id,CancellationToken cancellationToken=default) =>
        repository.FindByIdAsync(id,cancellationToken);

    /// <inheritdoc/>
    public Task<string> SaveAsync(
        CarAduitFree item,long userId,long? epsId,long? tenantId,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if(userId<=0)throw new ArgumentOutOfRangeException(nameof(userId));
        ValidateLength(item.Id,50,nameof(item.Id));
        ValidateLength(item.ConfirmId,50,nameof(item.ConfirmId));
        ValidateLength(item.CarNo,100,nameof(item.CarNo));
        ValidateLength(item.OrgId,100,nameof(item.OrgId));
        ValidateLength(item.OrgName,100,nameof(item.OrgName));
        ValidateLength(item.BackCol1,100,nameof(item.BackCol1));
        ValidateLength(item.BackCol2,100,nameof(item.BackCol2));
        ValidateLength(item.Remark,500,nameof(item.Remark));
        if(item.Amount is < 0m)throw new ArgumentOutOfRangeException(nameof(item.Amount),"处理金额不能为负数。");
        return repository.SaveAsync(item,userId,epsId,tenantId,cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var values=ids.Where(x=>!string.IsNullOrWhiteSpace(x)).Select(x=>x.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if(values.Length>500)throw new ArgumentOutOfRangeException(nameof(ids),"单次最多处理 500 条补缴处理明细。");
        if(values.Any(x=>x.Length>50))throw new ArgumentException("明细 ID 不能超过 50 个字符。",nameof(ids));
        return await repository.SoftDeleteAsync(values,cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateLength(string? value,int max,string name)
    {
        if(value?.Length>max)throw new ArgumentException($"字段长度不能超过 {max} 个字符。",name);
    }
}
