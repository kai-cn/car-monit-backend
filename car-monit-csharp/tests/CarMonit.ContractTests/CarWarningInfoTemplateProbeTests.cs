using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CarMonit.ContractTests;

/// <summary>验证原 Java EasyPOI 预警导出模板资源以及 t.xxx 数据字段标记。</summary>
[TestFixture]
public sealed class CarWarningInfoTemplateTests
{
    /// <summary>确认模板可解析，含表头和数据行，且所有数据列均能识别为 C# 模型字段标记。</summary>
    [Test]
    public void OriginalTemplate_ContainsValidEasyPoiRowMarkers()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carWarningInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        Assert.That(sheet.LastRowUsed(), Is.Not.Null);
        Assert.That(sheet.Row(1).LastCellUsed(), Is.Not.Null);
        var lastColumn = sheet.Row(2).LastCellUsed()?.Address.ColumnNumber ?? 0;
        Assert.That(lastColumn, Is.GreaterThan(0));

        for (var column = 1; column <= lastColumn; column++)
        {
            var marker = sheet.Cell(2, column).GetString();
            Assert.That(Regex.IsMatch(marker, @"t\.[A-Za-z][A-Za-z0-9]*"), Is.True,
                $"第 {column} 列缺少 t.xxx 数据字段标记。");
        }
    }
}
