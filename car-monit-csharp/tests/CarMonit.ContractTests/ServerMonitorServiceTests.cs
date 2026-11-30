/*
 * @description 验证服务器监控数值转换、Linux CPU tick 解析和 Java 文件大小显示兼容。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Infrastructure.Monitoring;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>服务器监控采集算法的跨平台契约测试。</summary>
[TestFixture]
public sealed class ServerMonitorServiceTests
{
    /// <summary>验证磁盘大小格式兼容 Java Server.convertFileSize 的单位和精度。</summary>
    [TestCase(0L, "0 B")]
    [TestCase(1024L, "1.0 KB")]
    [TestCase(1536L, "1.5 KB")]
    [TestCase(2048L * 1024L, "2.0 MB")]
    [TestCase(2L * 1024L * 1024L * 1024L, "2.0 GB")]
    public void FormatFileSize_UsesRuoYiUnitsAndPrecision(long bytes, string expected)
    {
        Assert.That(ServerMonitorService.FormatFileSize(bytes), Is.EqualTo(expected));
    }

    /// <summary>验证 /proc/stat 聚合 CPU 行解析并保留 iowait 字段。</summary>
    [Test]
    public void ParseLinuxCpuTicks_ParsesAggregateCpuLine()
    {
        var ticks = ServerMonitorService.ParseLinuxCpuTicks("cpu 100 20 30 400 50 6 7 8");

        Assert.That(ticks, Is.Not.Null);
        Assert.That(ticks!.User, Is.EqualTo(100));
        Assert.That(ticks.IoWait, Is.EqualTo(50));
        Assert.That(ticks.Total, Is.EqualTo(621));
    }

    /// <summary>验证非法行和不完整行被安全拒绝。</summary>
    [TestCase("")]
    [TestCase("cpu")]
    [TestCase("cpu 1 2 invalid 4")]
    [TestCase("cpu0 1 2 3 4")]
    public void ParseLinuxCpuTicks_RejectsMalformedInput(string line)
    {
        Assert.That(ServerMonitorService.ParseLinuxCpuTicks(line), Is.Null);
    }
}
