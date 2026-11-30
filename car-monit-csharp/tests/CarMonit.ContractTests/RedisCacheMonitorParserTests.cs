/*
 * @description 验证 Redis INFO commandstats 解析不输出命令参数并保留调用次数。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Infrastructure.Monitoring;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>Redis commandstats 解析器契约。</summary>
[TestFixture]
public sealed class RedisCacheMonitorParserTests
{
    /// <summary>只提取命令名和 calls 数值，忽略 usec 和无效项。</summary>
    [Test]
    public void ParseCommandStats_ExtractsCallsOnly()
    {
        var values = new Dictionary<string, string>
        {
            ["cmdstat_get"] = "calls=42,usec=1000,usec_per_call=23.80",
            ["cmdstat_set"] = "calls=9,usec=250,usec_per_call=27.7",
            ["cmdstat_eval"] = "calls=7,usec=999,usec_per_call=142.7",
            ["not-a-command"] = "calls=999",
            ["cmdstat_broken"] = "usec=1"
        };

        var stats = RedisCacheMonitorParser.ParseCommandStats(values);

        Assert.That(stats.Select(item => item.Name), Is.EqualTo(new[] { "eval", "get", "set" }));
        Assert.That(stats.Select(item => item.Value), Is.EqualTo(new[] { "7", "42", "9" }));
    }
}
