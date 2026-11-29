using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>临时输出 Java 异常流水导出模板的列/字段占位，供迁移实现核对。</summary>
[TestFixture]
public sealed class CarExceptRecordTemplateProbeTests
{
    /// <summary>列出原始模板单元格内容，测试通过后应改为确定性映射断言。</summary>
    [Test]
    public void ProbeLegacyExceptionTemplate()
    {
        var assembly=Assembly.Load("CarMonit.Infrastructure");
        var name=assembly.GetManifestResourceNames()
            .Single(x=>x.EndsWith("exportCarExcept.xlsx",StringComparison.OrdinalIgnoreCase));
        using var stream=assembly.GetManifestResourceStream(name)!;
        using var workbook=new XLWorkbook(stream);
        var sheet=workbook.Worksheet(1);
        var cells=sheet.CellsUsed().Select(cell=>$"{sheet.Name}!{cell.Address}=[{cell.GetString()}]").ToArray();
        Assert.Fail(string.Join("\n",cells));
    }
}
