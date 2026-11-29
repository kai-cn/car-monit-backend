using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证后台查询日志筛选 SQL 与 Java Mapper 保持一致。</summary>
[TestFixture]
public sealed class CarQueryLogMigrationTests
{
    /// <summary>验证用户名模糊匹配、其他字段精确匹配及结束时间包含边界。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyLogFilters()
    {
        var parts = CarQueryLogSqlBuilder.Build(new CarQueryLogQuery
        {
            UserId = "10001",
            UserName = "管理员",
            UserIp = "10.0.0.8",
            ModelType = "1",
            MenuPoint = "2",
            CreateBy = 10001,
            ApplyTime1 = "2026-01-01 00:00:00",
            ApplyTime2 = "2026-01-02 12:30:00"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.user_name LIKE CONCAT('%', @userName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.user_ip = @userIp"));
        Assert.That(parts.WhereSql, Does.Contain("t.model_type = @modelType"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time <= STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Not.Contain("管理员"));
        Assert.That(parts.Parameters["@userName"], Is.EqualTo("管理员"));
    }
}
