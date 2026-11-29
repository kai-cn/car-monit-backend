/*
 * @description 提供异常追缴记录查询服务；记录写入由可疑车辆人工核实事务统一负责。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>异常追缴记录查询应用服务。</summary>
/// <param name="repository">异常追缴记录仓储。</param>
public sealed class CarExceptRecordService(ICarExceptRecordRepository repository) : ICarExceptRecordService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarExceptRecord>> QueryAsync(CarExceptRecordQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryPageAsync(CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarExceptRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);
    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarExceptRecord> Rows, long Total)> QueryOrganizationPageAsync(
        CarExceptRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryOrganizationPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarExceptRecordSaveResult> SaveAsync(
        CarExceptRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default) =>
        repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken);
    /// <inheritdoc/>
    public Task<CarExceptRecord?> CountByPlateAsync(string carNo, string? status = null, CancellationToken cancellationToken = default) =>
        repository.CountByPlateAsync(carNo, status, cancellationToken);

    /// <inheritdoc/>
    public Task<string> GetConfirmIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.GetConfirmIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public Task<CarExceptRecordDeleteResult> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(ids, cancellationToken);

    /// <inheritdoc/>
    public Task<int> DeleteByCarIdAsync(string carId, CancellationToken cancellationToken = default) =>
        repository.DeleteByCarIdAsync(carId, cancellationToken);

    /// <inheritdoc/>
    public Task<int> UpdateStatusAsync(IReadOnlyList<string> ids, string status, CancellationToken cancellationToken = default) =>
        repository.UpdateStatusAsync(ids, status, cancellationToken);
}

