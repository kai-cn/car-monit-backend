using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;
using System.Text.RegularExpressions;

namespace CarMonit.ContractTests;

/// <summary>验证 Java exportCarExcept.xlsx 的三层表头和 21 列 EasyPOI 字段顺序。</summary>
[TestFixture]
public sealed class CarExceptRecordTemplateTests
{
    /// <summary>确保模板中合并的业务分组表头、数据字段标记与 C# 导出写入顺序完全一致。</summary>
    [Test]
    public void OriginalTemplate_PreservesHeadersAndAllTwentyOneFieldMarkers()
    {
        var assembly=Assembly.Load("CarMonit.Infrastructure");
        var name=assembly.GetManifestResourceNames()
            .Single(x=>x.EndsWith("exportCarExcept.xlsx",StringComparison.OrdinalIgnoreCase));
        using var stream=assembly.GetManifestResourceStream(name)!;
        using var workbook=new XLWorkbook(stream);
        var sheet=workbook.Worksheet(1);

        Assert.That(sheet.Cell(1,1).GetString(),Is.EqualTo("少交高速公路通行费流水明细表"));
        var headerExpectations=new Dictionary<int,string>
        {
            [1]="序号",[2]="出口收费站",[3]="出口时间",[4]="通行PASSID",[5]="车牌",
            [6]="交易车型",[7]="车种",[8]="入口站",[9]="入口时间",[10]="漏交通行费类型",
            [12]="交易金额",[15]="应交金额",[18]="实际追交金额",[21]="备注"
        };
        foreach(var (column,value) in headerExpectations)
            Assert.That(sheet.Cell(2,column).GetString(),Is.EqualTo(value));

        var fields=new[]
        {
            "sort","outStation","outTimeStr","passType","carNo","carType","carVehicle",
            "inStation","inTimeStr","carNoQuery","escapedType","carNoQuery","carNoQuery",
            "chargeAmount","carNoQuery","carNoQuery","totalAmount","carNoQuery","carNoQuery",
            "difAmount","remark"
        };
        for(var index=0;index<fields.Length;index++)
        {
            var value=sheet.Cell(4,index+1).GetString();
            var match=Regex.Match(value,@"t\.([A-Za-z][A-Za-z0-9]*)");
            Assert.That(match.Success,Is.True,$"第 {index+1} 列缺少 t.xxx 占位符。");
            Assert.That(match.Groups[1].Value,Is.EqualTo(fields[index]));
        }
        Assert.That(sheet.Cell(4,1).GetString(),Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(4,21).GetString(),Does.EndWith("remark}}"));
    }
}
