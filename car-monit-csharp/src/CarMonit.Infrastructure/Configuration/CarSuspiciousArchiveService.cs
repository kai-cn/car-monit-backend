/*
 * @description 计算 Java 可疑车辆归档的中国时区 30 天窗口并调用原子归档仓储。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>可疑车辆历史归档服务。</summary>
/// <param name="repository">单事务当前/历史表归档仓储。</param>
/// <param name="timeProvider">可替换的时钟，便于测试固定 cutoff。</param>
public sealed class CarSuspiciousArchiveService(
    ICarSuspiciousArchiveRepository repository,
    TimeProvider timeProvider) : ICarSuspiciousArchiveService
{
    /// <summary>时区 ID，优先使用跨平台 IANA 名称。</summary>
    public const string ChinaTimeZoneId = "Asia/Shanghai";

    /// <summary>Java 任务归档窗口天数。</summary>
    public const int RetentionWindowDays = 30;

    /// <inheritdoc/>
    public async Task<CarSuspiciousArchiveResult> ArchiveOlderThan30DaysAsync(
        CancellationToken cancellationToken = default)
    {
        var now = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), ResolveChinaTimeZone());
        var cutoff = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Unspecified)
            .AddDays(-RetentionWindowDays);

        var result = await repository.ArchiveBeforeAsync(cutoff, cancellationToken).ConfigureAwait(false);
        return new CarSuspiciousArchiveResult(
            result.ArchivedCount, result.DeletedCurrentCount, cutoff);
    }

    private static TimeZoneInfo ResolveChinaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ChinaTimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }
    }
}
