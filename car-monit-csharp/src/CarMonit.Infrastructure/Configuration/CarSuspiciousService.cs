/*
 * @description 实现可疑车辆候选记录查询、历史只读、详情核实明细装载和安全 CRUD 用例。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>可疑车辆候选主档应用服务。</summary>
/// <param name="repository">当前/历史可疑车辆仓储。</param>
/// <param name="checkRepository">人工核实明细仓储。</param>
/// <remarks>本服务只维护候选管理记录；核实后的异常追缴写入和 Redis 重点车辆缓存变更由独立事务用例负责。</remarks>
public sealed class CarSuspiciousService(
    ICarSuspiciousRepository repository,
    ICarSuspiciousCheckRepository checkRepository) : ICarSuspiciousService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarSuspicious>> QueryAsync(
        CarSuspiciousQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(NormalizeQuery(query), cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryPageAsync(
        CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(NormalizeQuery(query), Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryByPlatePageAsync(
        CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (string.IsNullOrWhiteSpace(query.CarNo))
        {
            query.CarNo = "-1";
        }

        return QueryPageAsync(query, pageNum, pageSize, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<CarSuspicious?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var item = await repository.FindByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            return null;
        }

        item.CheckList = await checkRepository.QueryAsync(
            new CarSuspiciousCheckQuery { CarId = id }, cancellationToken).ConfigureAwait(false);
        return item;
    }

    /// <inheritdoc/>
    public async Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryHistoryPageAsync(
        CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
    {
        return await repository.QueryHistoryPageAsync(
            NormalizeQuery(query), Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<CarSuspicious?> FindHistoryByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindHistoryByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CarSuspicious>> QueryTop10Async(CancellationToken cancellationToken = default) =>
        repository.QueryTop10Async(cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarSuspicious item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId), "可疑车辆写入必须具有有效登录用户。");
        }

        ValidateLength(item.Id, 50, nameof(item.Id));
        ValidateLength(item.PlateColor, 10, nameof(item.PlateColor));
        ValidateLength(item.CarNo, 100, nameof(item.CarNo));
        ValidateLength(item.CarType, 50, nameof(item.CarType));
        ValidateLength(item.CarVehicle, 50, nameof(item.CarVehicle));
        ValidateLength(item.PassType, 100, nameof(item.PassType));
        ValidateLength(item.InStationId, 100, nameof(item.InStationId));
        ValidateLength(item.InStation, 100, nameof(item.InStation));
        ValidateLength(item.OutStationId, 100, nameof(item.OutStationId));
        ValidateLength(item.OutStation, 100, nameof(item.OutStation));
        ValidateLength(item.GantryStationId, 100, nameof(item.GantryStationId));
        ValidateLength(item.GantrytStation, 100, nameof(item.GantrytStation));
        ValidateLength(item.OutGantryStationId, 100, nameof(item.OutGantryStationId));
        ValidateLength(item.OutGantrytStation, 100, nameof(item.OutGantrytStation));
        ValidateLength(item.FileIds, 500, nameof(item.FileIds));
        ValidateLength(item.OutFileIds, 500, nameof(item.OutFileIds));
        ValidateLength(item.EscapedType, 50, nameof(item.EscapedType));
        ValidateLength(item.EscapedTypeName, 200, nameof(item.EscapedTypeName));
        ValidateLength(item.IsExcept, 1, nameof(item.IsExcept));
        ValidateLength(item.ExceptRemark, 500, nameof(item.ExceptRemark));
        ValidateLength(item.ExceptFileIds, 500, nameof(item.ExceptFileIds));
        ValidateLength(item.CheckStatus, 10, nameof(item.CheckStatus));
        ValidateLength(item.OrgId, 100, nameof(item.OrgId));
        ValidateLength(item.OrgName, 100, nameof(item.OrgName));
        ValidateLength(item.IsWhite, 10, nameof(item.IsWhite));
        ValidateLength(item.WhiteRemark, 500, nameof(item.WhiteRemark));
        ValidateLength(item.WhiteFileIds, 500, nameof(item.WhiteFileIds));
        ValidateLength(item.RoadCode, 128, nameof(item.RoadCode));
        ValidateLength(item.RoadName, 128, nameof(item.RoadName));
        ValidateLength(item.SectionCode, 128, nameof(item.SectionCode));
        ValidateLength(item.SectionName, 128, nameof(item.SectionName));
        ValidateLength(item.TrackId, 100, nameof(item.TrackId));
        ValidateLength(item.BackCol1, 100, nameof(item.BackCol1));
        ValidateLength(item.BackCol2, 100, nameof(item.BackCol2));
        ValidateLength(item.Status, 10, nameof(item.Status));
        ValidateLength(item.Remark, 500, nameof(item.Remark));
        ValidateMediumText(item.TrackJosn, nameof(item.TrackJosn));
        ValidateMediumText(item.TrackNames, nameof(item.TrackNames));

        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(
        IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条可疑车辆记录。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("可疑车辆 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    private static CarSuspiciousQuery NormalizeQuery(CarSuspiciousQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!string.IsNullOrWhiteSpace(query.SectionCode))
        {
            query.SectionCode = query.SectionCode.Trim().TrimEnd(',');
            if (query.SectionCode.Contains("all", StringComparison.OrdinalIgnoreCase))
            {
                query.SectionCode = null;
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Code))
        {
            query.TrackNames = query.Code.Trim();
        }

        return query;
    }

    private static void ValidateMediumText(string? value, string parameterName)
    {
        if (value is not null && Encoding.UTF8.GetByteCount(value) > 16_777_215)
        {
            throw new ArgumentOutOfRangeException(parameterName, "轨迹 MEDIUMTEXT 内容超过 MySQL 16 MiB-1 字节上限。");
        }
    }

    private static void ValidateLength(string? value, int maximum, string parameterName)
    {
        if (value is not null && value.Length > maximum)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"字段长度不能超过 {maximum} 个字符。");
        }
    }
}
