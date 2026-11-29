/*
 * @description 实现可疑车辆人工核实明细的查询、CRUD 和父记录事务清理端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>可疑车辆人工核实明细服务。</summary>
/// <param name="repository">人工核实明细 MySQL 仓储。</param>
public sealed class CarSuspiciousCheckService(ICarSuspiciousCheckRepository repository) : ICarSuspiciousCheckService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarSuspiciousCheck>> QueryAsync(
        CarSuspiciousCheckQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarSuspiciousCheck> Rows, long Total)> QueryPageAsync(
        CarSuspiciousCheckQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarSuspiciousCheck?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarSuspiciousCheck item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId), "人工核实明细写入必须具有有效登录用户。");
        ValidateLength(item.Id, 50, nameof(item.Id));
        ValidateLength(item.CarId, 50, nameof(item.CarId));
        ValidateLength(item.CarNo, 100, nameof(item.CarNo));
        ValidateLength(item.SuspicousFlag, 1, nameof(item.SuspicousFlag));
        ValidateLength(item.EscapedType, 50, nameof(item.EscapedType));
        ValidateLength(item.BackCol1, 100, nameof(item.BackCol1));
        ValidateLength(item.BackCol2, 100, nameof(item.BackCol2));
        ValidateLength(item.Remark, 500, nameof(item.Remark));
        ValidateLength(item.Status, 10, nameof(item.Status));
        if (item.Attachments is not null && Encoding.UTF8.GetByteCount(item.Attachments) > 65_535)
            throw new ArgumentOutOfRangeException(nameof(item.Attachments), "附件内容超过 MySQL TEXT 65535 字节上限。");
        ValidateMoney(item.ChargeAmount, nameof(item.ChargeAmount));
        ValidateMoney(item.TotalAmount, nameof(item.TotalAmount));
        ValidateMoney(item.DifAmount, nameof(item.DifAmount));
        return await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条核实明细。");
        if (normalized.Any(value => value.Length > 50)) throw new ArgumentException("核实明细 ID 不能超过 50 个字符。", nameof(ids));
        return await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<int> DeleteBySuspiciousIdAsync(
        string suspiciousId, DbConnectionContext context, CancellationToken cancellationToken = default) =>
        repository.HardDeleteBySuspiciousIdAsync(suspiciousId, context, cancellationToken);

    private static void ValidateMoney(decimal? value, string parameterName)
    {
        if (value is null) return;
        if (decimal.Round(value.Value, 2) != value.Value ||
            decimal.Abs(value.Value) >= 100_000_000_000_000_000m)
            throw new ArgumentOutOfRangeException(parameterName, "金额必须符合数据库 decimal(19,2) 精度与范围。");
    }

    private static void ValidateLength(string? value, int maximum, string parameterName)
    {
        if (value is not null && value.Length > maximum)
            throw new ArgumentOutOfRangeException(parameterName, $"字段长度不能超过 {maximum} 个字符。");
    }
}
