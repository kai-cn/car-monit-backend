using System.Reflection;
using ClosedXML.Excel;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>检查 Java EasyPOI 预警车辆导出模板的实际单元格布局。</summary>
[TestFixture]
public sealed class CarWarningInfoTemplateProbeTests
{
    /// <summary>把模板占位符写入 NUnit 输出，确认导出映射字段而不臆造列名。</summary>
    [Test]
    public void ProbeOriginalTemplate()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var name = assembly.GetManifestResourceNames()
            .Single(item => item.EndsWith("carWarningInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        foreach (var cell in sheet.CellsUsed())
            TestContext.Progress.WriteLine($"{sheet.Name}!{cell.Address}=[{cell.GetString()}]");
        Assert.That(sheet.CellsUsed().Any(), Is.True);
    }
}
