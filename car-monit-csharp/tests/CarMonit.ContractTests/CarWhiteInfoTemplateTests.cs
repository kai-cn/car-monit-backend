using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>验证原 Java EasyPOI 白名单导出模板的表头和循环字段。</summary>
[TestFixture]
public sealed class CarWhiteInfoTemplateTests
{
    /// <summary>验证六列表头与模板占位字段顺序没有被 C# 改写。</summary>
    [Test]
    public void OriginalTemplate_HasExpectedHeaderAndLoopCells()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carWhiteInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var expected = new[] { "车牌颜色", "车牌号", "车型", "车种", "轴数", "备注" };
        var fields = new[] { "carNo", "carType", "carVehicle", "carNum" };

        for (var index = 0; index < expected.Length; index++)
        {
            Assert.That(sheet.Cell(1, index + 1).GetString(), Is.EqualTo(expected[index]));
        }

        Assert.That(sheet.Cell(2, 1).GetString(), Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(2, 1).GetString(), Does.Contain("t.plateColor"));
        for (var index = 0; index < fields.Length; index++)
        {
            Assert.That(sheet.Cell(2, index + 2).GetString(), Is.EqualTo("t." + fields[index]));
        }
        Assert.That(sheet.Cell(2, 6).GetString(), Is.EqualTo("t.remark}}"));
    }
}
