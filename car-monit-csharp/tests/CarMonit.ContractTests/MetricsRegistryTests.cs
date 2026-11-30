/*
 * @description 验证 MetricsRegistry 并发计数与 gauge 读写。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Infrastructure.Monitoring;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>指标注册表并发契约。</summary>
[TestFixture]
public sealed class MetricsRegistryTests
{
    /// <summary>验证并行累加后计数准确且 gauge 可单独更新。</summary>
    [Test]
    public void MetricsRegistry_AccumulatesCountersAndOverwritesGauges()
    {
        var registry = new MetricsRegistry();
        Parallel.For(0, 10_000, _ => registry.Increment("api.request"));
        registry.Add("api.timeout", 7);
        registry.SetGauge("export.active", 4);
        registry.AddGauge("export.active", -1);

        Assert.That(registry.Counter("api.request"), Is.EqualTo(10_000));
        Assert.That(registry.Counter("api.timeout"), Is.EqualTo(7));
        Assert.That(registry.Gauge("export.active"), Is.EqualTo(3));
        Assert.That(registry.Counters()["api.request"], Is.EqualTo(10_000));
    }
}
