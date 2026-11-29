using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>验证原 Java EasyPOI 白名单导出模板资源与字段排列。</summary>
[TestFixture]
public sealed class CarWhiteInfoTemplateTests
{
    /// <summary>检查模板真实表头和循环占位字段，防止导出列错位。</summary>
    [Test]
    public void OriginalTemplate_HasExpectedHeaderAndLoopCells()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("carWhiteInfo.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var lines = sheet.CellsUsed().Select(cell => $"{cell.Address}=[{cell.GetString()}]").ToArray();
        Assert.Fail(string.Join("\n", lines));
    }
}
