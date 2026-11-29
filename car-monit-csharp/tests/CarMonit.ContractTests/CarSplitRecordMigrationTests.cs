/*
 * @description 验证拆分流水管理记录与 Java Mapper、Controller 和精度约束的一致性。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>覆盖 CarSplitRecord 的精确筛选、时间边界、金额精度和批量删除限制。</summary>
[TestFixture]
public sealed class CarSplitRecordMigrationTests
{
    /// <summary>所有 Java Mapper 筛选字段和逻辑删除约束都必须映射为参数化 SQL。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyFiltersAndDateRange()
    {
        var parts = CarSplitRecordSqlBuilder.Build(new CarSplitRecordQuery
        {
            Id = "split-1",
            CarId = "car-1",
            CarNo = "赣A12345",
            CarType = "2",
            CarVehicle = "1",
            PassType = "2",
            InStationId = "in-1",
            InStation = "吉安东",
            InTime = new DateTime(2026, 1, 1, 8, 30, 0),
            OutStationId = "out-1",
            OutStation = "南昌西",
            OutTime = new DateTime(2026, 1, 2, 10, 30, 0),
            Amount = 123.45m,
            BackCol1 = "a",
            BackCol2 = "b",
            Status = "0",
            Sort = 10,
            EpsId = 100,
            TenantId = 200,
            CreateBy = 300,
            ApplyTime1 = "2026-01-01",
            ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_split_record t"));
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        foreach (var fragment in new[]
        {
            "t.id = @id", "t.car_id = @carId", "t.car_no = @carNo",
            "t.car_type = @carType", "t.car_vehicle = @carVehicle", "t.pass_type = @passType",
            "t.in_station_id = @inStationId", "t.in_station = @inStation", "t.in_time = @inTime",
            "t.out_station_id = @outStationId", "t.out_station = @outStation", "t.out_time = @outTime",
            "t.amount = @amount", "t.back_col1 = @backCol1", "t.back_col2 = @backCol2",
            "t.status = @status", "t.sort = @sort", "t.eps_id = @epsId",
            "t.tenant_id = @tenantId", "t.create_by = @createBy"
        })
        {
            Assert.That(parts.WhereSql, Does.Contain(fragment));
        }

        Assert.That(parts.WhereSql, Does.Contain("t.create_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.Parameters["@amount"], Is.EqualTo(123.45m));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }

    /// <summary>验证用户身份、字符串列长度及 decimal(19,2) 精度限制。</summary>
    [Test]
    public async Task Service_RejectsInvalidIdentityAndStorageValues()
    {
        var service = new CarSplitRecordService(new FakeRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarSplitRecord(), 0, null, null));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarSplitRecord { Amount = 1.234m }, 100, null, null));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarSplitRecord { Amount = 10_000_000_000_000_000_000m }, 100, null, null));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarSplitRecord { CarNo = new string('A', 101) }, 100, null, null));
    }

    /// <summary>验证批量删除受单次 500 条和主键 50 字符限制。</summary>
    [Test]
    public async Task Service_RejectsUnsafeDeleteBatch()
    {
        var service = new CarSplitRecordService(new FakeRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.DeleteAsync(Enumerable.Range(1, 501).Select(value => value.ToString()).ToArray()));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.DeleteAsync([new string('x', 51)]));
    }

    private sealed class FakeRepository : ICarSplitRecordRepository
    {
        public Task<IReadOnlyList<CarSplitRecord>> QueryAsync(
            CarSplitRecordQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarSplitRecord>>([]);

        public Task<(IReadOnlyList<CarSplitRecord> Rows, long Total)> QueryPageAsync(
            CarSplitRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<CarSplitRecord>)[], 0L));

        public Task<CarSplitRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarSplitRecord?>(null);

        public Task<string> SaveAsync(
            CarSplitRecord item, long userId, long? epsId, long? tenantId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult("generated-split-record-id");

        public Task<int> SoftDeleteAsync(
            IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }
}
