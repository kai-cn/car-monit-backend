using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>检查原 Java EasyPOI 预警导出模板的表头和行占位符。</summary>
[TestFixture]
public sealed class CarWarningInfoTemplateProbeTests
{
    /// <summary>输出模板中已使用单元格的真实地址和值，供 C# 导出服务精确对齐。</summary>
    [Test]
    public void ProbeOriginalTemplate()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carWarningInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var workbook = new XLWorkbook(stream);
        var lines = workbook.Worksheets.SelectMany(sheet =>
            sheet.CellsUsed().Select(cell => $"{sheet.Name}!{cell.Address}=[{cell.GetString()}]"))
            .Take(160).ToArray();
        Assert.Fail(string.Join("\n", lines));
    }
}
