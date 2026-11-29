/*
 * @description 锁定 Java CarAduitFreeMapper incomeDetailList 的两来源状态过滤与 UNION ALL 语义。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>补缴收入明细 SQL 的 Java Mapper 契约测试。</summary>
[TestFixture]
public sealed class ReplenishmentStatisticsSqlTests
{
    /// <summary>
    /// 验证处理明细只包含 status=0，而确认单不额外应用 status 条件。
    /// </summary>
    [Test]
    public void IncomeDetailsFromSql_PreservesSourceSpecificStatusRules()
    {
        var sql = ReplenishmentStatisticsSqlBuilder.BuildIncomeDetailsFromSql();

        var auditSource = sql[..sql.IndexOf("UNION ALL", StringComparison.Ordinal)];
        var confirmSource = sql[sql.IndexOf("UNION ALL", StringComparison.Ordinal)..];

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("UNION ALL"));
            Assert.That(auditSource, Does.Contain("a.del_flag='0' AND a.status='0'"));
            Assert.That(confirmSource, Does.Contain("FROM car_confim_free a"));
            Assert.That(confirmSource, Does.Contain("WHERE a.del_flag='0'"));
            Assert.That(confirmSource, Does.Not.Contain("a.status='0'"));
            Assert.That(sql, Does.EndWith(") x"));
        });
    }
}
