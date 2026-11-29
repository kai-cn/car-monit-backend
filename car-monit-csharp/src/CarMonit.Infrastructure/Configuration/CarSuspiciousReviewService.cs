/*
 * @description 协调原子人工核实事务和提交后 Redis 车辆快照刷新。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>可疑车辆人工核实应用服务。</summary>
/// <param name="repository">同一 MySQL 事务的多表写入仓储。</param>
/// <param name="snapshotRefresher">刷新 API/Java 共用车辆 Redis 快照。</param>
/// <param name="logger">缓存刷新失败诊断日志。</param>
public sealed class CarSuspiciousReviewService(
    ICarSuspiciousReviewRepository repository,
    ICarInfoRedisSnapshotRefresher snapshotRefresher,
    ILogger<CarSuspiciousReviewService> logger) : ICarSuspiciousReviewService
{
    /// <inheritdoc/>
    public async Task<CarSuspiciousReviewOutcome> ReviewAsync(
        CarSuspicious request, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var database = await repository.ReviewAsync(
            request, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
        if (!database.Success)
        {
            return new CarSuspiciousReviewOutcome(
                false, database.Message, database.SuspiciousId, database.EscapedAmount, database.EscapedTypes, false);
        }

        try
        {
            // NOTE: MySQL has committed. Finish cache refresh even if the browser disconnects after commit.
            await snapshotRefresher.RefreshAsync(CancellationToken.None).ConfigureAwait(false);
            return new CarSuspiciousReviewOutcome(
                true, database.Message, database.SuspiciousId, database.EscapedAmount, database.EscapedTypes, true);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "可疑车辆核实已提交，但 Redis 车辆快照刷新失败；SuspiciousId={SuspiciousId}",
                database.SuspiciousId);
            return new CarSuspiciousReviewOutcome(
                true, database.Message, database.SuspiciousId, database.EscapedAmount, database.EscapedTypes, false);
        }
    }
}
