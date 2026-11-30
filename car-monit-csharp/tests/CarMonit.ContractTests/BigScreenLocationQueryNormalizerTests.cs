/*
 * @description 验证 Java 大屏地图 type/code/sentinel 和 section_all 参数归一行为。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Traffic;
using CarMonit.Domain.Monitoring;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>BigScreenController.normalizeParam 的跨语言契约测试。</summary>
[TestFixture]
public sealed class BigScreenLocationQueryNormalizerTests
{
    /// <summary>验证收费站/门架/服务区未选具体编码时产生对应抓拍类型 sentinel。</summary>
    [TestCase("1", "StationCapture")]
    [TestCase("2", "GantryCapture")]
    [TestCase("3", "ServiceAreaCapture")]
    public void Normalize_EmitsCaptureTypeSentinel(string type, string sentinel)
    {
        var query = BigScreenLocationQueryNormalizer.Normalize(new CarLocationParam { Type = type });

        Assert.That(query.CaptureType, Is.EqualTo(sentinel));
    }

    /// <summary>验证具体设备编码保留为 term 值，而不是被改成 capture sentinel。</summary>
    [Test]
    public void Normalize_PreservesSelectedDeviceCode()
    {
        var query = BigScreenLocationQueryNormalizer.Normalize(new CarLocationParam
        {
            Type = "2",
            Code = "G123"
        });

        Assert.That(query.GantryCode, Is.EqualTo("G123"));
        Assert.That(query.CaptureType, Is.Null);
    }

    /// <summary>验证“全部路段” sentinel 清空筛选。</summary>
    [Test]
    public void Normalize_ClearsAllSectionSentinel()
    {
        var query = BigScreenLocationQueryNormalizer.Normalize(new CarLocationParam
        {
            SectionCode = "all"
        });

        Assert.That(query.SectionCode, Is.Null);
    }

    /// <summary>验证非法设备类型被拒绝。</summary>
    [Test]
    public void Normalize_RejectsUnsupportedType()
    {
        Assert.Throws<ArgumentException>(() => BigScreenLocationQueryNormalizer.Normalize(
            new CarLocationParam { Type = "4", Code = "invalid" }));
    }
}
