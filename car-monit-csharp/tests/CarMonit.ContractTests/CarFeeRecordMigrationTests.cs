using CarMonit.Application.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证 car_fee_record 与 Java Mapper 的主要查询契约。</summary>
[TestFixture]
public sealed class CarFeeRecordMigrationTests
{
    /// <summary>验证列表软删除、精确字段及创建日期范围筛选。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyExactFiltersAndDateRange()
    {
        var parts = CarFeeRecordSqlBuilder.Build(new CarFeeRecordQuery
        {
            Id = "fee-1", CarId = "car-1", CarNo = "赣A12345", CarType = "2", CarVehicle = "1",
            InStationId = "S001", InStation = "吉安北", InTime = new DateOnly(2026, 1, 1),
            OutStationId = "S009", OutStation = "吉安南", OutTime = new DateOnly(2026, 1, 2),
            ChargeType = "1", Amount = 12.50m, ExceptId = "except-1",
            BackCol1 = "x1", BackCol2 = "x2", Status = "0", Sort = 5,
            EpsId = 10, TenantId = 20, CreateBy = 30,
            ApplyTime1 = "2026-01-01", ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_id = @carId"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_no = @carNo"));
        Assert.That(parts.WhereSql, Does.Contain("t.in_time = @inTime"));
        Assert.That(parts.WhereSql, Does.Contain("t.out_time = @outTime"));
        Assert.That(parts.WhereSql, Does.Contain("t.except_id = @exceptId"));
        Assert.That(parts.WhereSql, Does.Contain("STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
        Assert.That(parts.Parameters["@amount"], Is.EqualTo(12.50m));
        Assert.That(parts.Parameters["@inTime"], Is.EqualTo(new DateTime(2026, 1, 1)));
    }
}
