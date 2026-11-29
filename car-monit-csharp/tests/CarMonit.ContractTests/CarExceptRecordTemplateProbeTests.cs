using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>探测 Java exportCarExcept.xlsx 的原始列和 EasyPOI 字段占位符。</summary>
[TestFixture]
public sealed class CarExceptRecordTemplateProbeTests
{
    /// <summary>打印原模板所有使用单元格，供正式导出映射使用。</summary>
    [Test]
    public void ProbeLegacyExceptionTemplate()
    {
        var assembly=Assembly.Load("CarMonit.Infrastructure");
        var name=assembly.GetManifestResourceNames()
            .Single(x=>x.EndsWith("exportCarExcept.xlsx",StringComparison.OrdinalIgnoreCase));
        using var stream=assembly.GetManifestResourceStream(name)!;
        using var workbook=new XLWorkbook(stream);
        var sheet=workbook.Worksheet(1);
        var cells=sheet.CellsUsed().ToArray();
        foreach(var cell in cells)
            TestContext.Progress.WriteLine($"{sheet.Name}!{cell.Address}=[{cell.GetString()}]");
        Assert.That(cells.Length,Is.GreaterThan(0));
    }
}
