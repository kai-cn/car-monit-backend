/*
 * @description 验证 RuoYi 响应、分页和车辆 DTO 的基础 JSON 契约。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies NUnit 5、System.Text.Json
 */
using System.Text.Json;
using System.Text.Encodings.Web;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Vehicles;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 Java/C# 共用响应字段的初始契约测试。</summary>
[TestFixture]
public sealed class RuoYiContractTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>验证默认成功响应码、中文消息和 null data 缺失行为。</summary>
    [Test]
    public void AjaxResult_PreservesJavaStatusMessagesAndOmitsNullData()
    {
        var result = AjaxResult.Success();
        var json = JsonSerializer.Serialize(result, Json);
        Assert.That(result.IsSuccess(), Is.True);
        Assert.That(result["code"], Is.EqualTo(200));
        Assert.That(result["msg"], Is.EqualTo("操作成功"));
        Assert.That(json, Does.Not.Contain("\"data\""));
        Assert.That(AjaxResult.Warn("提醒").IsWarn(), Is.True);
        Assert.That(AjaxResult.Error().IsError(), Is.True);
        Assert.That(AjaxResult.Error()["msg"], Is.EqualTo("操作失败"));
    }

    /// <summary>验证表格分页响应保持 RuoYi 的 camelCase JSON 字段。</summary>
    [Test]
    public void TableDataInfo_PreservesRuoYiWireFieldNames()
    {
        var value = new TableDataInfo
        {
            Total = 1,
            Rows = [new { carNo = "赣A12345" }],
            Code = 200,
            Msg = "查询成功"
        };
        var json = JsonSerializer.Serialize(value, Json);
        Assert.That(json, Does.Contain("\"total\":1"));
        Assert.That(json, Does.Contain("\"rows\""));
        Assert.That(json, Does.Contain("\"code\":200"));
    }

    /// <summary>验证排序别名映射和 SQL 排序列白名单拒绝注入内容。</summary>
    [Test]
    public void PageDomain_NormalizesSortAliasesAndRequiresAllowList()
    {
        var page = new PageDomain { OrderByColumn = "createTime", IsAsc = "descending" };
        Assert.That(page.GetOrderBy(), Is.EqualTo("create_time desc"));
        Assert.That(page.TryBuildSafeOrderBy(
            new HashSet<string>(StringComparer.Ordinal) { "create_time", "id" }, out var order), Is.True);
        Assert.That(order, Is.EqualTo("create_time desc"));
        page.OrderByColumn = "id desc; drop table car_info";
        Assert.That(page.TryBuildSafeOrderBy(
            new HashSet<string>(StringComparer.Ordinal) { "create_time", "id" }, out _), Is.False);
    }

    /// <summary>验证 CarInfo 的车牌字段、decimal 金额和 yyyy-MM-dd 日期 JSON 语义。</summary>
    [Test]
    public void CarInfo_PreservesCamelCaseDecimalAndDateOnly()
    {
        var value = new CarInfo
        {
            CarNo = "赣A12345",
            EscapedAmount = 123.45m,
            LastPassTime = new DateOnly(2025, 8, 18)
        };
        var json = JsonSerializer.Serialize(value, Json);
        Assert.That(json, Does.Contain("\"carNo\":\"赣A12345\""));
        Assert.That(json, Does.Contain("\"escapedAmount\":123.45"));
        Assert.That(json, Does.Contain("\"lastPassTime\":\"2025-08-18\""));
    }
}
