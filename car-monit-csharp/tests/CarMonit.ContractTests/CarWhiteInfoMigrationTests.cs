using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证白名单 Mapper 查询契约。</summary>
[TestFixture]
public sealed class CarWhiteInfoMigrationTests
{
    /// <summary>验证列表过滤软删除记录，并按旧 Mapper 精确/模糊字段构造参数化 SQL。</summary>
    [Test]
    public void QueryBuilder_UsesLegacyWhiteListFilters()
    {
        var parts = CarWhiteInfoSqlBuilder.Build(new CarWhiteInfoQuery
        {
            CarNo = "赣A12345", CarNoQuery = "A12", PlateColor = "1", CarType = "2", EpsId = 101
        });
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_no = @carNo"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_no LIKE CONCAT('%', @carNoQuery, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.plate_color = @plateColor"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_type = @carType"));
        Assert.That(parts.Parameters["@carNoQuery"], Is.EqualTo("A12"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }
}
