using ClosedXML.Excel;
using NUnit.Framework;
using System.Reflection;

namespace CarMonit.ContractTests;

/// <summary>验证随 Java 后台发布的查询日志 XLSX 模板列顺序和 EasyPOI 字段占位符。</summary>
[TestFixture]
public sealed class CarQueryLogTemplateTests
{
    private static readonly string[] ExpectedHeaders =
    [
        "用户名称",
        "用户IP",
        "模块菜单",
        "模块功能",
        "创建时间",
        "查询条件"
    ];

    private static readonly string[] ExpectedMarkers =
    [
        "{{$fe:entitylist t.userName",
        "t.userIp",
        "t.modelType",
        "t.menuPoint",
        "t.createTime",
        "t.queryCondition}}"
    ];

    /// <summary>模板保留 Java 原始六列及实体字段次序，供 C# 导出服务按列反射赋值。</summary>
    [Test]
    public void OriginalTemplate_ContainsLegacyHeadersAndFields()
    {
        using var workbook = OpenOriginalTemplate();
        var sheet = workbook.Worksheet(1);

        for (var column = 1; column <= ExpectedHeaders.Length; column++)
        {
            Assert.That(
                sheet.Cell(1, column).GetString(),
                Is.EqualTo(ExpectedHeaders[column - 1]),
                $"模板第 {column} 列表头必须保持 Java 原始名称。");
            Assert.That(
                sheet.Cell(2, column).GetString(),
                Is.EqualTo(ExpectedMarkers[column - 1]),
                $"模板第 {column} 列必须保持 EasyPOI 字段标记。");
        }

        Assert.That(sheet.Row(1).LastCellUsed()?.Address.ColumnNumber,
            Is.EqualTo(ExpectedHeaders.Length));
        Assert.That(sheet.Row(2).LastCellUsed()?.Address.ColumnNumber,
            Is.EqualTo(ExpectedMarkers.Length));
    }

    /// <summary>验证原 Java 模板以嵌入资源的形式随 Infrastructure 程序集发布。</summary>
    [Test]
    public void EmbeddedTemplate_IsAvailableInInfrastructureAssembly()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("queryLog.xlsx", StringComparison.OrdinalIgnoreCase));

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("找不到嵌入的 queryLog.xlsx。");
        Assert.That(stream.CanRead, Is.True);
        Assert.That(stream.Length, Is.GreaterThan(0));
    }

    private static XLWorkbook OpenOriginalTemplate()
    {
        var assembly = Assembly.Load("CarMonit.Infrastructure");
        var resource = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("queryLog.xlsx", StringComparison.OrdinalIgnoreCase));
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("找不到嵌入的 queryLog.xlsx。");
        return new XLWorkbook(stream);
    }
}
