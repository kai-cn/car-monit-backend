/*
 * @description 验证人工核实业务成功/拒绝和数据库提交后 Redis 刷新的边界。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using CarMonit.Infrastructure.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证人工核实协调服务不在数据库事务失败时刷新 Redis。</summary>
[TestFixture]
public sealed class CarSuspiciousReviewServiceTests
{
    /// <summary>失败的数据库业务状态不会刷新任何车辆缓存。</summary>
    [Test]
    public async Task Review_WhenRepositoryRejects_DoesNotRefreshRedis()
    {
        var refresher = new FakeSnapshotRefresher();
        var service = new CarSuspiciousReviewService(
            new FakeReviewRepository(new CarSuspiciousReviewResult(false, "可疑车辆异常流水已追缴！", null, 0m, "")),
            refresher, NullLogger<CarSuspiciousReviewService>.Instance);

        var result = await service.ReviewAsync(new CarSuspicious { Id = "sus-1" }, 100, null, null);

        Assert.That(result.Success, Is.False);
        Assert.That(result.CacheRefreshed, Is.False);
        Assert.That(refresher.CallCount, Is.Zero);
    }

    /// <summary>数据库成功但 Redis 故障时仍报告业务成功，避免客户端重放已提交的核实事务。</summary>
    [Test]
    public async Task Review_WhenRedisRefreshFails_ReportsCommittedSuccessWithoutRetrySignal()
    {
        var refresher = new FakeSnapshotRefresher { Error = new InvalidOperationException("Redis down") };
        var service = new CarSuspiciousReviewService(
            new FakeReviewRepository(new CarSuspiciousReviewResult(true, "操作成功！", "sus-1", 100.25m, "1,3")),
            refresher, NullLogger<CarSuspiciousReviewService>.Instance);

        var result = await service.ReviewAsync(new CarSuspicious { Id = "sus-1" }, 100, null, null);

        Assert.That(result.Success, Is.True);
        Assert.That(result.CacheRefreshed, Is.False);
        Assert.That(result.SuspiciousId, Is.EqualTo("sus-1"));
        Assert.That(result.EscapedAmount, Is.EqualTo(100.25m));
        Assert.That(refresher.CallCount, Is.EqualTo(1));
    }

    /// <summary>数据库和缓存均成功时返回普通成功状态。</summary>
    [Test]
    public async Task Review_WhenDatabaseAndRedisSucceed_ReturnsSuccess()
    {
        var refresher = new FakeSnapshotRefresher();
        var service = new CarSuspiciousReviewService(
            new FakeReviewRepository(new CarSuspiciousReviewResult(true, "操作成功！", "sus-2", 20m, "2")),
            refresher, NullLogger<CarSuspiciousReviewService>.Instance);

        var result = await service.ReviewAsync(new CarSuspicious { Id = "sus-2" }, 100, null, null);

        Assert.That(result.Success, Is.True);
        Assert.That(result.CacheRefreshed, Is.True);
        Assert.That(refresher.CallCount, Is.EqualTo(1));
    }

    private sealed class FakeReviewRepository(CarSuspiciousReviewResult outcome)
        : ICarSuspiciousReviewRepository
    {
        public Task<CarSuspiciousReviewResult> ReviewAsync(
            CarSuspicious request, long userId, long? epsId, long? tenantId,
            CancellationToken cancellationToken = default) => Task.FromResult(outcome);
    }

    private sealed class FakeSnapshotRefresher : ICarInfoRedisSnapshotRefresher
    {
        public int CallCount { get; private set; }
        public Exception? Error { get; init; }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Error is null ? Task.CompletedTask : Task.FromException(Error);
        }
    }
}
