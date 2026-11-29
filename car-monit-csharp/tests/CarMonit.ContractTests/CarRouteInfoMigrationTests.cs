/*
 * @description 验证常用路线主档 SQL 查询条件、输入校验与模板导出契约。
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

/// <summary>验证 CarRouteInfo 迁移与 Java Mapper/Controller 的主要契约。</summary>
[TestFixture]
public sealed class CarRouteInfoMigrationTests
{
    /// <summary>验证 Mapper 所有精确筛选字段和整日创建时间范围均保留。</summary>
    [Test]
    public void QueryBuilder_PreservesAllLegacyRouteInfoFilters()
    {
        var parts = CarRouteInfoSqlBuilder.Build(new CarRouteInfoQuery
        {
            Id = "route-1",
            CarId = "car-1",
            CarNo = "赣A12345",
            CarType = "2",
            CarVehicle = "1",
            CarNum = 6,
            StartAddress = "吉安东",
            StartLongitude = "114.9",
            StartLatitude = "27.1",
            EndAddress = "南昌西",
            EndLongitude = "115.8",
            EndLatitude = "28.7",
            RouteDetail = "[{\"gantryCode\":\"G45\"}]",
            BackCol1 = "extra-1",
            BackCol2 = "extra-2",
            Status = "0",
            Sort = 10,
            EpsId = 100,
            TenantId = 200,
            CreateBy = 300,
            ApplyTime1 = "2026-01-01",
            ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_route_info t"));
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        foreach (var column in new[]
        {
            "t.id = @id", "t.car_id = @carId", "t.car_no = @carNo",
            "t.car_type = @carType", "t.car_vehicle = @carVehicle", "t.car_num = @carNum",
            "t.start_address = @startAddress", "t.start_longitude = @startLongitude",
            "t.start_latitude = @startLatitude", "t.end_address = @endAddress",
            "t.end_longitude = @endLongitude", "t.end_latitude = @endLatitude",
            "t.route_detail = @routeDetail", "t.back_col1 = @backCol1",
            "t.back_col2 = @backCol2", "t.status = @status", "t.sort = @sort",
            "t.eps_id = @epsId", "t.tenant_id = @tenantId", "t.create_by = @createBy"
        })
        {
            Assert.That(parts.WhereSql, Does.Contain(column));
        }

        Assert.That(parts.WhereSql, Does.Contain("t.create_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.Parameters["@routeDetail"], Is.EqualTo("[{\"gantryCode\":\"G45\"}]"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }

    /// <summary>验证管理路线服务拒绝越界值和空用户 ID。</summary>
    [Test]
    public async Task Service_ValidatesAuditIdentityAndRouteJsonLimit()
    {
        var service = new CarRouteInfoService(new FakeRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarRouteInfo(), userId: 0, epsId: null, tenantId: null));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(
                new CarRouteInfo { RouteDetail = new string('x', 1_048_577) },
                userId: 100, epsId: null, tenantId: null));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(
                new CarRouteInfo { CarNo = new string('x', 101) },
                userId: 100, epsId: null, tenantId: null));
    }

    /// <summary>验证单批删除数量和主键长度均受限。</summary>
    [Test]
    public async Task Service_RejectsUnsafeDeleteBatch()
    {
        var service = new CarRouteInfoService(new FakeRepository());
        var ids = Enumerable.Range(1, 501).Select(value => value.ToString()).ToArray();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.DeleteAsync(ids));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.DeleteAsync([new string('x', 51)]));
    }

    private sealed class FakeRepository : ICarRouteInfoRepository
    {
        public Task<IReadOnlyList<CarRouteInfo>> QueryAsync(
            CarRouteInfoQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarRouteInfo>>([]);

        public Task<(IReadOnlyList<CarRouteInfo> Rows, long Total)> QueryPageAsync(
            CarRouteInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<CarRouteInfo>)[], 0L));

        public Task<CarRouteInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarRouteInfo?>(null);

        public Task<string> SaveAsync(
            CarRouteInfo item, long userId, long? epsId, long? tenantId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult("generated-route-id");

        public Task<int> SoftDeleteAsync(
            IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }
}
