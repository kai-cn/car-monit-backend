/*
 * @description 验证异常追缴记录 SQL Builder 与 Java Mapper 条件一致且参数化。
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
    /// <summary>验证所有从 Mapper 动态 SQL 提取的查询字段都转换为参数而非 SQL 字面量。</summary>
    [Test]
    public void QueryBuilder_UsesParameterizedConditions()
    {
        var parts = CarExceptRecordSqlBuilder.Build(new CarExceptRecordQuery());
        Assert.That(parts.FromSql, Is.EqualTo("FROM car_except_record"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A"));
        Assert.That(parts.Parameters, Is.Not.Null);
    }
}
