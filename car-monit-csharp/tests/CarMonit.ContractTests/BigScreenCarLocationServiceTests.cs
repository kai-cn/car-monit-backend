/*
 * @description 验证 Redis 重点车辆快照地图过滤与坐标映射遵循 Java CommonUtil.isExitsStr 规则。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using CarMonit.Domain.Vehicles;
using CarMonit.Infrastructure.Configuration;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>重点车辆地图点位过滤器契约。</summary>
[TestFixture]
public sealed class BigScreenCarLocationServiceTests
{
    /// <summary>验证任一逗号分隔编码匹配且只返回 status=1 且坐标有效的车辆。</summary>
    [Test]
    public async Task Query_FiltersActiveVehiclesByAnyCommaDelimitedCode()
    {
        var service = new BigScreenCarLocationService(new FakeReader(
        [
            new CarInfo
            {
                Id = "1", Status = "1", CarNo = "赣A12345", CarType = "2",
                GantryCode = "G100,G200", RoadCode = "G45",
                LastPassLongitude = "115.91", LastPassLatitude = "27.11"
            },
            new CarInfo { Id = "2", Status = "0", CarNo = "赣A99999",
                GantryCode = "G100", LastPassLongitude = "115", LastPassLatitude = "27" },
            new CarInfo { Id = "3", Status = "1", CarNo = "赣B88888",
                GantryCode = "G300", LastPassLongitude = "bad", LastPassLatitude = "27" }
        ]));

        var rows = await service.QueryAsync(new CarLocationParam
        {
            SectionCode = "G100,G400",
            CarNoQuery = "赣A"
        });

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0].Id, Is.EqualTo("1"));
        Assert.That(rows[0].Lon, Is.EqualTo(115.91m));
        Assert.That(rows[0].Lat, Is.EqualTo(27.11m));
    }

    private sealed class FakeReader(IReadOnlyList<CarInfo> rows) : ICarInfoSnapshotReader
    {
        public Task<IReadOnlyList<CarInfo>?> GetCarListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarInfo>?>(rows);
    }
}
