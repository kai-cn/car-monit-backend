/*
 * @description 验证可疑车辆归档截止时间按中国自然日减 30 天计算，且仓储返回行数完整透传。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Configuration;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证可疑车辆 30 天归档时间窗。</summary>
[TestFixture]
public sealed class CarSuspiciousArchiveServiceTests
{
    /// <summary>验证 UTC 跨日时仍按 Asia/Shanghai 的自然日计算截止日期。</summary>
    [Test]
    public async Task Archive_UsesChinaLocalMidnightThirtyDaysAgo()
    {
        var repository = new FakeRepository();
        var fixedTime = new FixedTimeProvider(new DateTimeOffset(2026, 11, 29, 16, 30, 0, TimeSpan.Zero));
        var service = new CarSuspiciousArchiveService(repository, fixedTime);

        var result = await service.ArchiveOlderThan30DaysAsync();

        Assert.That(result.CutoffChinaLocal, Is.EqualTo(new DateTime(2026, 10, 31, 0, 0, 0)));
        Assert.That(repository.LastCutoff, Is.EqualTo(result.CutoffChinaLocal));
        Assert.That(result.ArchivedCount, Is.EqualTo(120));
        Assert.That(result.DeletedCurrentCount, Is.EqualTo(127));
    }

    private sealed class FakeRepository : ICarSuspiciousArchiveRepository
    {
        public DateTime? LastCutoff { get; private set; }

        public Task<CarSuspiciousArchiveRepositoryResult> ArchiveBeforeAsync(
            DateTime cutoffLocal, CancellationToken cancellationToken = default)
        {
            LastCutoff = cutoffLocal;
            return Task.FromResult(new CarSuspiciousArchiveRepositoryResult(120, 127));
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
