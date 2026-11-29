using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证车辆档案 SQL 与 Java Mapper 的关键筛选契约。</summary>
[TestFixture]
public sealed class CarInfoMigrationTests
{
    /// <summary>验证列表必须排除逻辑删除记录和所有异常流程均已关闭的车辆。</summary>
    [Test]
    public void QueryBuilder_PreservesLogicalDeleteAndExceptionVisibilityRules()
    {
        var parts = CarInfoSqlBuilder.Build(new CarInfo());
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("FROM car_except_record"));
        Assert.That(parts.WhereSql, Does.Contain("SUM(CASE WHEN status = '0' THEN 1 ELSE 0 END)"));
        Assert.That(parts.WhereSql, Does.Contain("exception_state.except_num = 0"));
    }

    /// <summary>验证精确、模糊和时间筛选值均参数化。</summary>
    [Test]
    public void QueryBuilder_ParameterizesVehicleFilters()
    {
        var parts = CarInfoSqlBuilder.Build(new CarInfo
        {
            CarNo = "赣A12345", OrgName = "吉安", RoadName = "G45",
            TollName = "收费站", CarNoQuery = "A12",
            ApplyTime1 = "2026-01-01", ApplyTime2 = "2026-01-31", Flag = "noTrack"
        });

        Assert.That(parts.WhereSql, Does.Contain("t.car_no = @carNo"));
        Assert.That(parts.WhereSql, Does.Contain("t.org_name LIKE CONCAT('%', @orgName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.road_name LIKE CONCAT('%', @roadName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.toll_name LIKE CONCAT('%', @tollName, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_no LIKE CONCAT('%', @carNoQuery, '%')"));
        Assert.That(parts.WhereSql, Does.Contain("STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Contain("zdata_trail_tracks"));
        Assert.That(parts.Parameters["@orgName"], Is.EqualTo("吉安"));
        Assert.That(parts.WhereSql, Does.Not.Contain("吉安"));
    }

    /// <summary>验证车牌规范化和缺失车牌校验。</summary>
    [Test]
    public async Task Service_NormalizesPlateAndRejectsMissingPlate()
    {
        var repository = new FakeRepository();
        var service = new CarInfoService(repository);
        var item = new CarInfo { CarNo = "赣 A 12345" };

        await service.SaveAsync(item, 100, 101);

        Assert.That(repository.Saved!.CarNo, Is.EqualTo("赣A12345"));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.SaveAsync(new CarInfo { CarNo = " " }, 100, 101));
    }

    /// <summary>验证服务限制单批删除数量。</summary>
    [Test]
    public async Task Service_RejectsOversizedDeleteBatch()
    {
        var service = new CarInfoService(new FakeRepository());
        var ids = Enumerable.Range(1, 501).Select(value => value.ToString()).ToArray();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.DeleteAsync(ids));
    }

    private sealed class FakeRepository : ICarInfoRepository
    {
        public CarInfo? Saved { get; private set; }

        public Task<IReadOnlyList<CarInfo>> QueryAsync(CarInfo query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarInfo>>([]);

        public Task<(IReadOnlyList<CarInfo> Rows, long Total)> QueryPageAsync(
            CarInfo query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<CarInfo>)[], 0L));

        public Task<CarInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarInfo?>(null);

        public Task<CarInfoSaveResult> SaveAsync(
            CarInfo item, long userId, long? epsId, CancellationToken cancellationToken = default)
        {
            Saved = item;
            item.Id ??= "generated-id";
            return Task.FromResult(new CarInfoSaveResult(CarInfoSaveStatus.Saved, item.Id));
        }

        public Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }
}
