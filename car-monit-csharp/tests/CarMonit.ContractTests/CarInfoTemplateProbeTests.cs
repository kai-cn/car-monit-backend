using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>临时探查 Java EasyPOI 导出模板的 sheet 和单元格占位结构。</summary>
[TestFixture]
public sealed class CarInfoTemplateProbeTests
{
    /// <summary>输出模板的实际占位内容，供 C# 模板填充逻辑按原文件实现。</summary>
    [Test]
    public void ProbeOriginalTemplate()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var workbook = new XLWorkbook(stream);
        var lines = workbook.Worksheets.SelectMany(sheet =>
                sheet.CellsUsed().Select(cell => $"{sheet.Name}!{cell.Address}=[{cell.GetString()}]"))
            .Take(250)
            .ToArray();
        Assert.Fail(string.Join("\n", lines));
    }
}
