using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证路线明细查询条件与 Java CarRouteDetailMapper.xml 一致。</summary>
[TestFixture]
public sealed class CarRouteDetailMigrationTests
{
    /// <summary>精确、模糊、时间和软删除规则均应以参数形式表达。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyRouteDetailFilters()
    {
        var parts = CarRouteDetailSqlBuilder.Build(new CarRouteDetailQuery
        {
            RouteId = "route-1", CarId = "car-1", CarNo = "赣A12345",
            DataSource = "2", DataSourceName = "收费站", LastPassTime = new DateOnly(2026, 1, 1),
            LastPassType = "1", RoadSectionId = "S01", RoadSectionName = "吉安",
            NextPassTime = new DateOnly(2026, 1, 2), NextPassType = "2",
            OrgId = "org-1", OrgName = "管理中心", ApplyTime1 = "2026-01-01", ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.route_id = @routeId"));
        Assert.That(parts.WhereSql, Does.Contain("t.data_source_name LIKE CONCAT('%', @dataSourceName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.road_section_name LIKE CONCAT('%', @roadSectionName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.org_name LIKE CONCAT('%', @orgName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
        Assert.That(parts.Parameters["@lastPassTime"], Is.EqualTo(new DateTime(2026, 1, 1)));
    }
}
