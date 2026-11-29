using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证异常流水 Mapper 两种列表模式的时间、状态和补缴 ID 筛选。</summary>
[TestFixture]
public sealed class CarExceptRecordMigrationTests
{
    /// <summary>默认列表入口时间下限与出口时间上限分开过滤，站点名称和车牌号使用包含匹配。</summary>
    [Test]
    public void QueryBuilder_DefaultModePreservesEntryAndExitWindow()
    {
        var parts=CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery
        {
            CarNoQuery="赣A",InStation="南昌",OutStation="吉安",
            ApplyTime1="2026-01-01 00:00:00",ApplyTime2="2026-01-02 23:59:59",
            Status="0",ExceptIds="e1,e2"
        });
        Assert.That(parts.WhereSql,Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql,Does.Contain("t.in_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql,Does.Contain("t.out_time <= STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql,Does.Contain("t.car_no LIKE CONCAT('%', @carNoQuery, '%')"));
        Assert.That(parts.WhereSql,Does.Contain("FIND_IN_SET(t.id, @exceptIds) > 0"));
        Assert.That(parts.Parameters["@status"],Is.EqualTo("0"));
        Assert.That(parts.WhereSql,Does.Not.Contain("赣A"));
        Assert.That(parts.OrderBySql,Does.Contain("t.create_time DESC"));
    }

    /// <summary>单位列表按创建日期边界和差额倒序排序，并使用单位条件下推。</summary>
    [Test]
    public void QueryBuilder_OrganizationModeUsesCreationDayAndOrgFilter()
    {
        var parts=CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery
        {
            EpsId=1001,
            ApplyTime1="2026-01-01",
            ApplyTime2="2026-01-31",
            ApplyTime3="2026-01-01 00:00:00",
            ApplyTime4="2026-01-31 23:59:59"
        },organizationMode:true);
        Assert.That(parts.WhereSql,Does.Contain("t.create_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql,Does.Contain("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql,Does.Contain("t.out_time >= STR_TO_DATE(@applyTime3"));
        Assert.That(parts.WhereSql,Does.Contain("t.out_time <= STR_TO_DATE(@applyTime4"));
        Assert.That(parts.WhereSql,Does.Contain("t.eps_id = @orgId"));
        Assert.That(parts.Parameters["@orgId"],Is.EqualTo("1001"));
        Assert.That(parts.OrderBySql,Does.Contain("t.dif_amount DESC"));
    }
}
