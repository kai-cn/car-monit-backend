/*
 * @description 验证异常追缴记录 SQL Builder 与 Java Mapper 的组织筛选、ID 集合及安全参数化契约。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>异常追缴记录查询契约测试。</summary>
[TestFixture]
public sealed class CarExceptRecordMigrationTests
{
    /// <summary>验证 SQL Builder 对所有动态值使用参数，而不是拼接到 SQL。</summary>
    [Test]
    public void QueryBuilder_UsesParameterizedConditions()
    {
        var parts = CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery());
        Assert.That(parts.FromSql, Is.EqualTo("FROM car_except_record t"));
        Assert.That(parts.WhereSql, Does.Contain("del_flag"));
        Assert.That(parts.Parameters, Is.Empty);
    }

    /// <summary>验证补缴单的逗号分隔异常 ID 被拆为参数，并去重。</summary>
    [Test]
    public void QueryBuilder_UsesBoundParametersForExceptionIdSet()
    {
        var parts = CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery
        {
            ExceptIds = "record-1,record-2,record-1",
            OrgId = 101,
            CarNo = "赣A12345"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_except_record t"));
        Assert.That(parts.WhereSql, Does.Contain("id IN (@exceptId0, @exceptId1)"));
        Assert.That(parts.WhereSql, Does.Contain("`eps_id` = @orgId"));
        Assert.That(parts.WhereSql, Does.Contain("`car_no` = @carNo"));
        Assert.That(parts.Parameters["@exceptId0"], Is.EqualTo("record-1"));
        Assert.That(parts.Parameters["@exceptId1"], Is.EqualTo("record-2"));
        Assert.That(parts.Parameters["@orgId"], Is.EqualTo(101L));
        Assert.That(parts.Parameters["@carNo"], Is.EqualTo("赣A12345"));
        Assert.That(parts.WhereSql, Does.Not.Contain("record-1"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }

    /// <summary>验证异常 ID 集合设有上限，防止过大 IN 子句消耗数据库资源。</summary>
    [Test]
    public void QueryBuilder_RejectsMoreThanFiveHundredExceptionIds()
    {
        var ids = string.Join(',', Enumerable.Range(1, 501).Select(index => "record-" + index));
        Assert.That(
            () => CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery { ExceptIds = ids }),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}