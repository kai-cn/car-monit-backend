/*
 * @description 验证 car_track_info 管理 CRUD SQL、坐标解析、存储容量和历史轨迹查询门禁。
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

/// <summary>验证 CarTrackInfo 管理记录与 Java Mapper/Service 的字段和筛选一致性。</summary>
[TestFixture]
public sealed class CarTrackInfoMigrationTests
{
    /// <summary>验证所有 Mapper 查询条件、路段名称模糊查询和包含结束时刻语义。</summary>
    [Test]
    public void QueryBuilder_PreservesLegacyFieldsAndTimeRange()
    {
        var parts = CarTrackInfoSqlBuilder.Build(new CarTrackInfoQuery
        {
            Id = "track-meta-1", CarId = "car-1", CarNo = "赣A12345",
            Longitude = "114.9", Latitude = "27.1", DeviceType = "gantry",
            DeviceNo = "G45001", LaneNo = "02",
            SnapTime = new DateTime(2026, 1, 1, 8, 30, 0),
            ReceiveTime = new DateTime(2026, 1, 1, 8, 30, 1),
            SnapPic = "https://images.example.invalid/snap.jpg",
            RoadSectionId = "sec-1", RoadSectionName = "吉安",
            BackCol1 = "b1", BackCol2 = "b2", Status = "0",
            Sort = 10, EpsId = 20, TenantId = 30, CreateBy = 40,
            ApplyTime1 = "2026-01-01 00:00:00",
            ApplyTime2 = "2026-01-31 23:59:59"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_track_info t"));
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        foreach (var fragment in new[]
        {
            "t.id = @id", "t.car_id = @carId", "t.car_no = @carNo",
            "t.longitude = @longitude", "t.latitude = @latitude",
            "t.device_type = @deviceType", "t.device_no = @deviceNo", "t.lane_no = @laneNo",
            "t.snap_time = @snapTime", "t.receive_time = @receiveTime", "t.snap_pic = @snapPic",
            "t.road_section_id = @roadSectionId", "t.back_col1 = @backCol1",
            "t.back_col2 = @backCol2", "t.status = @status", "t.sort = @sort",
            "t.eps_id = @epsId", "t.tenant_id = @tenantId", "t.create_by = @createBy"
        })
        {
            Assert.That(parts.WhereSql, Does.Contain(fragment));
        }

        Assert.That(parts.WhereSql, Does.Contain("t.road_section_name LIKE @roadSectionName"));
        Assert.That(parts.Parameters["@roadSectionName"], Is.EqualTo("%吉安%"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time <= STR_TO_DATE(@applyTime2"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }

    /// <summary>验证用户审计身份和 MySQL TEXT/MEDIUMTEXT 列容量。</summary>
    [Test]
    public async Task Service_RejectsInvalidIdentityAndOversizedTextFields()
    {
        var service = new CarTrackInfoService(new FakeRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarTrackInfo(), 0, null, null));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarTrackInfo { SnapPic = new string('x', 65_536) }, 100, null, null));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarTrackInfo { TrackJosn = new string('x', 16_777_216) }, 100, null, null));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await service.SaveAsync(new CarTrackInfo { CarNo = new string('x', 101) }, 100, null, null));
    }

    /// <summary>无效坐标字符串不会导致整个列表读取失败。</summary>
    [Test]
    public async Task Service_EnrichesOnlyValidDecimalCoordinates()
    {
        var repository = new FakeRepository
        {
            Rows = [
                new CarTrackInfo { Longitude = "114.9", Latitude = "27.1" },
                new CarTrackInfo { Longitude = "not-a-number", Latitude = null }
            ]
        };
        var service = new CarTrackInfoService(repository);
        var rows = await service.QueryAsync(new CarTrackInfoQuery());

        Assert.That(rows[0].LongitudeDec, Is.EqualTo(114.9m));
        Assert.That(rows[0].LatitudeDec, Is.EqualTo(27.1m));
        Assert.That(rows[1].LongitudeDec, Is.Null);
        Assert.That(rows[1].LatitudeDec, Is.Null);
    }

    private sealed class FakeRepository : ICarTrackInfoRepository
    {
        public IReadOnlyList<CarTrackInfo> Rows { get; set; } = [];
        public Task<IReadOnlyList<CarTrackInfo>> QueryAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rows);
        public Task<(IReadOnlyList<CarTrackInfo> Rows, long Total)> QueryPageAsync(
            CarTrackInfoQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult((Rows, (long)Rows.Count));
        public Task<CarTrackInfo?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarTrackInfo?>(null);
        public Task<string> SaveAsync(CarTrackInfo item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult("generated-car-track-id");
        public Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }
}
