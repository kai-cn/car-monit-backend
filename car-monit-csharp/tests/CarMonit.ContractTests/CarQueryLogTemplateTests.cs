using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>检查原 Java 查询日志模板的表头和 EasyPOI 字段占位符。</summary>
[TestFixture]
public sealed class CarQueryLogTemplateTests
{
    /// <summary>模板继续使用原始七列及原实体属性顺序。</summary>
    [Test]
    public void OriginalTemplate_ContainsLegacyHeadersAndFields()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("queryLog.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var headers = new[]
        {
            "用户ID", "用户名称", "用户IP",
            "模块菜单(1轨迹单2门架拍识3门架交易流水)",
            "模块功能(1查看2导出)", "查询条件", "备注"
        };
        var actual = Enumerable.Range(1, 8).Select(column => column + ":header=[" + sheet.Cell(1, column).GetString() + "] marker=[" + sheet.Cell(2, column).GetString() + "]").ToArray();
        Assert.Fail(string.Join(" | ", actual));

        Assert.That(sheet.Cell(2, 1).GetString(), Does.StartWith("{{$fe:entitylist"));
        Assert.That(sheet.Cell(2, 7).GetString(), Does.EndWith("remark}}"));
    }
}
