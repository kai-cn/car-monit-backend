using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>验证异常流水导入用 carExceptExport.xlsx 的多级表头列索引。</summary>
[TestFixture]
public sealed class CarExceptRecordImportTemplateTests
{
    /// <summary>确保导入模板第 2/3 行表头及 EasyPOI 数据字段标记不发生漂移。</summary>
    [Test]
    public void ImportTemplate_HasThreeHeaderRowsAndTwentyOneColumns()
    {
        var assembly=Assembly.Load("CarMonit.Infrastructure");
        var name=assembly.GetManifestResourceNames().Single(x=>x.EndsWith("carExceptExport.xlsx",StringComparison.OrdinalIgnoreCase));
        using var stream=assembly.GetManifestResourceStream(name)!;
        using var workbook=new XLWorkbook(stream);
        var sheet=workbook.Worksheet(1);
        Assert.That(sheet.Cell(1,1).GetString(),Does.Contain("少交高速公路通行费流水明细表"));
        var headers=new[]
        {
            "序号","出口收费站","出口时间","通行PASSID","车牌","交易车型","车种","入口站",
            "入口时间","漏交通行费类型","","交易金额","","","应交金额","","","实际追交金额","","","备注"
        };
        for(var index=0;index<headers.Length;index++)
            Assert.That(sheet.Cell(2,index+1).GetString(),Is.EqualTo(headers[index]));

        var subHeaders=new[]
        {
            "","","","","","","","","","一级类型","二级类型","省内","省外","小计",
            "省内","省外","小计","省内","省外","小计",""
        };
        for(var index=0;index<subHeaders.Length;index++)
            Assert.That(sheet.Cell(3,index+1).GetString(),Is.EqualTo(subHeaders[index]));

        Assert.That(sheet.Cell(4,1).GetString(),Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(4,21).GetString(),Does.EndWith("remark}}"));
    }

    /// <summary>验证车型代码到车种分组与车牌颜色后缀拆分保持 Java import 规则。</summary>
    [TestCase("1","1")]
    [TestCase("4","1")]
    [TestCase("11","2")]
    [TestCase("16","2")]
    [TestCase("21","3")]
    [TestCase("26","3")]
    [TestCase("50","99")]
    public void ImportRules_MapVehicleClass(string carType,string expected)
    {
        Assert.That(CarMonit.Infrastructure.Configuration.CarExceptRecordImportRules.MapCarVehicle(carType),
            Is.EqualTo(expected));
    }

    /// <summary>验证车牌与车牌颜色后缀按第一个下划线拆分并清理空白。</summary>
    [Test]
    public void ImportRules_SplitPlateAndColorSuffix()
    {
        var result=CarMonit.Infrastructure.Configuration.CarExceptRecordImportRules.SplitPlateColor("赣 A 12345_蓝牌");
        Assert.That(result.CarNo,Is.EqualTo("赣A12345"));
        Assert.That(result.PlateColorLabel,Is.EqualTo("蓝牌"));
    }
}
