using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>验证已迁移的 Java 车辆信息 XLSX 模板。</summary>
[TestFixture]
public sealed class CarInfoTemplateTests
{
    /// <summary>验证模板表头和 EasyPOI entitylist 字段顺序没有被 C# 改写。</summary>
    [Test]
    public void OriginalTemplate_HasLegacyHeaderAndLoopColumns()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var expected = new[]
        {
            "车牌颜色", "车牌号", "车型", "车种", "轴数", "逃费类型", "逃费金额（元）", "备注"
        };

        for (var index = 0; index < expected.Length; index++)
        {
            Assert.That(sheet.Cell(1, index + 1).GetString(), Is.EqualTo(expected[index]));
        }

        Assert.That(sheet.Cell(2, 1).GetString(), Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(2, 8).GetString(), Does.EndWith("remark}}"));
    }
}
