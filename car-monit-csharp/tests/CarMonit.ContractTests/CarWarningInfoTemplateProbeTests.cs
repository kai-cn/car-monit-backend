using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CarMonit.ContractTests;

/// <summary>验证原 Java EasyPOI 预警导出模板中的列名和模型属性顺序。</summary>
[TestFixture]
public sealed class CarWarningInfoTemplateTests
{
    /// <summary>确保 12 列表头、EasyPOI 字段映射和 C# 预警导出模型保持一致。</summary>
    [Test]
    public void OriginalTemplate_PreservesLegacyHeaderAndFieldOrder()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carWarningInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var expectedHeaders = new[]
        {
            "车牌颜色", "车牌号", "车型", "逃费类型", "逃费金额（元）", "最新经过位置",
            "经过时间", "入口站", "入口时间", "预计下一个通行时间", "预计下一个通行地址", "备注"
        };
        var expectedFields = new[]
        {
            "PlateColor", "CarNo", "CarType", "EscapedType", "EscapedAmount", "GantrytStation",
            "GantryTimeStr", "InStation", "InTimeStr", "NextPassTimeStr", "NextPassAddress", "Remark"
        };

        for (var index = 0; index < expectedHeaders.Length; index++)
        {
            Assert.That(sheet.Cell(1, index + 1).GetString(), Is.EqualTo(expectedHeaders[index]));
            var marker = sheet.Cell(2, index + 1).GetString();
            var match = Regex.Match(marker, @"t\.([A-Za-z][A-Za-z0-9]*)");
            Assert.That(match.Success, Is.True, $"第 {index + 1} 列缺少 t.xxx 字段标记。");
            Assert.That(match.Groups[1].Value, Is.EqualTo(expectedFields[index]));
            Assert.That(typeof(CarMonit.Domain.Warnings.CarWarningInfo).GetProperty(
                expectedFields[index], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase), Is.Not.Null);
        }

        Assert.That(sheet.Cell(2, 1).GetString(), Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(2, 12).GetString(), Does.EndWith("remark}}"));
    }
}
