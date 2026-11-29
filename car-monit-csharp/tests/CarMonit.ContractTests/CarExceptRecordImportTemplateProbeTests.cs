using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>临时诊断异常流水导入候选模板的实际工作表单元格。</summary>
[TestFixture]
public sealed class CarExceptRecordImportTemplateProbeTests
{
    /// <summary>输出两个原始候选 XLSX 的表头、合并分组和前五行值。</summary>
    [Test]
    public void ProbeImportCandidateTemplates()
    {
        var assembly=Assembly.Load("CarMonit.Infrastructure");
        var output=new List<string>();
        foreach(var name in new[]{"carExceptExport.xlsx","carExceptRecord.xlsx"})
        {
            var resource=assembly.GetManifestResourceNames().Single(x=>x.EndsWith(name,StringComparison.OrdinalIgnoreCase));
            using var stream=assembly.GetManifestResourceStream(resource)!;
            using var workbook=new XLWorkbook(stream);
            var sheet=workbook.Worksheet(1);
            output.Add($"TEMPLATE={name};ROWS={sheet.LastRowUsed()?.RowNumber()};COLS={sheet.LastColumnUsed()?.ColumnNumber()}");
            foreach(var cell in sheet.CellsUsed().Where(cell=>cell.Address.RowNumber<=6))
                output.Add($"{name}:{cell.Address}=[{cell.GetString()}]");
        }
        Assert.Fail(string.Join("\n",output));
    }
}
