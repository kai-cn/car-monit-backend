using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证预警车辆 SQL 与 Java Mapper 的在线/历史、轨迹设备和车辆字段过滤契约。</summary>
[TestFixture]
public sealed class CarWarningInfoMigrationTests
{
    /// <summary>在线列表必须关联有效车辆并按当天同步标记过滤。</summary>
    [Test]
    public void QueryBuilder_CurrentDateUsesActiveVehicleAndSyncDay()
    {
        var parts = CarWarningInfoSqlBuilder.Build(new CarWarningInfoQuery
        {
            Flag = "curDate",
            FlagTime = "20261129"
        });

        Assert.That(parts.FromSql, Does.Contain("LEFT JOIN car_info c ON t.car_id = c.id"));
        Assert.That(parts.WhereSql, Does.Contain("c.status = '1'"));
        Assert.That(parts.WhereSql, Does.Contain("t.back_col1 = @flagTime"));
        Assert.That(parts.Parameters["@flagTime"], Is.EqualTo("20261129"));
    }

    /// <summary>历史列表不应再限制当前车辆状态，而是排除当天同步批次。</summary>
    [Test]
    public void QueryBuilder_HistoryUsesNotCurrentSyncDay()
    {
        var parts = CarWarningInfoSqlBuilder.Build(new CarWarningInfoQuery
        {
            Flag = "histhory",
            FlagTime = "20261129"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.back_col1 <> @flagTime"));
        Assert.That(parts.WhereSql, Does.Not.Contain("c.status = '1'"));
    }

    /// <summary>验证轨迹范围使用 OR 组合，用户筛选值仍全部通过参数传递。</summary>
    [Test]
    public void QueryBuilder_UsesBoundParametersForTrackAndCarFilters()
    {
        var parts = CarWarningInfoSqlBuilder.Build(new CarWarningInfoQuery
        {
            CarNo = "赣A",
            RoadCode = "G45",
            SectionCodeList = ["S01", "S02"],
            CodeList = ["GantryCapture"],
            EscapedType = "2,3",
            PlateColor = "1"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.car_no LIKE CONCAT('%', @carNo, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.track_names LIKE CONCAT('%', @sectionCodeList0, '%') OR t.track_names LIKE CONCAT('%', @sectionCodeList1, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.track_names LIKE CONCAT('%', @codeList0, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("c.escaped_type LIKE CONCAT('%', @escapedType, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("c.plate_color = @plateColor"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A"));
        Assert.That(parts.Parameters["@roadCode"], Is.EqualTo("G45"));
    }
}
