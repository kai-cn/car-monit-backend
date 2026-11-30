/*
 * @description 验证系统监控日志查询 SQL 的 Java Mapper 等价过滤与参数化边界。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>系统登录和操作日志 SQL 构造器契约。</summary>
[TestFixture]
public sealed class SysMonitorLogSqlBuilderTests
{
    /// <summary>验证登录日志账号/IP 是 contains 匹配，状态精确匹配，日期按整天闭区间。</summary>
    [Test]
    public void BuildLogin_PreservesJavaMapperFilters()
    {
        var parts = SysMonitorLogSqlBuilder.BuildLogin(new SysLogininforQuery
        {
            UserName = "admin",
            Ipaddr = "10.1",
            Status = "0",
            BeginTime = new DateTime(2026, 1, 1, 13, 0, 0),
            EndTime = new DateTime(2026, 1, 7, 9, 30, 0)
        });

        Assert.That(parts.WhereSql, Does.Contain("ipaddr LIKE CONCAT('%', @ipaddr, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("status = @status"));
        Assert.That(parts.WhereSql, Does.Contain("user_name LIKE CONCAT('%', @userName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("login_time >= @beginTime"));
        Assert.That(parts.WhereSql, Does.Contain("login_time < @endExclusive"));
        Assert.That(parts.Parameters["@beginTime"], Is.EqualTo(new DateTime(2026, 1, 1)));
        Assert.That(parts.Parameters["@endExclusive"], Is.EqualTo(new DateTime(2026, 1, 8)));
    }

    /// <summary>验证操作日志业务类型数组、单业务类型和状态过滤可以同时存在。</summary>
    [Test]
    public void BuildOper_CombinesBusinessTypeAndStatusFilters()
    {
        var parts = SysMonitorLogSqlBuilder.BuildOper(new SysOperLogQuery
        {
            Title = "用户",
            OperName = "admin",
            BusinessType = 2,
            BusinessTypes = ["1,3", "5"],
            Status = 0
        });

        Assert.That(parts.WhereSql, Does.Contain("business_type = @businessType"));
        Assert.That(parts.WhereSql, Does.Contain("business_type IN (@businessType0, @businessType1, @businessType2)"));
        Assert.That(parts.WhereSql, Does.Contain("status = @status"));
        Assert.That(parts.Parameters["@businessType0"], Is.EqualTo(1));
        Assert.That(parts.Parameters["@businessType1"], Is.EqualTo(3));
        Assert.That(parts.Parameters["@businessType2"], Is.EqualTo(5));
    }

    /// <summary>验证日期倒置和非法业务类型参数被拒绝。</summary>
    [Test]
    public void QueryBuilders_RejectInvalidDateAndBusinessTypeValues()
    {
        Assert.Throws<ArgumentException>(() => SysMonitorLogSqlBuilder.BuildLogin(new SysLogininforQuery
        {
            BeginTime = new DateTime(2026, 2, 1),
            EndTime = new DateTime(2026, 1, 1)
        }));
        Assert.Throws<ArgumentException>(() => SysMonitorLogSqlBuilder.BuildOper(new SysOperLogQuery
        {
            BusinessTypes = ["1,not-an-int"]
        }));
    }
}
