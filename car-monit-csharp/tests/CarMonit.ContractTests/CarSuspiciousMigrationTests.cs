/*
 * @description 验证可疑车辆主档和人工核实明细的 Mapper 筛选、日期范围、金额边界与安全门禁。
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

/// <summary>覆盖 CarSuspicious/CarSuspiciousCheck 的主要跨层契约。</summary>
[TestFixture]
public sealed class CarSuspiciousMigrationTests
{
    /// <summary>验证主 Mapper 精确筛选、contains 条件、section_all 归一和入口时间边界。</summary>
    [Test]
    public void SuspiciousSqlBuilder_PreservesJavaMapperSearchSemantics()
    {
        var parts = CarSuspiciousSqlBuilder.Build(new CarSuspiciousQuery
        {
            Id = "sus-1", PlateColor = "1", CarNo = "赣A12345", CarType = "2",
            CarVehicle = "1", CarNum = 6, PassType = "2",
            InStationId = "in-1", InStation = "吉安东", InTime = new DateTime(2026, 1, 1, 8, 0, 0),
            OutStationId = "out-1", OutStation = "南昌西", OutTime = new DateTime(2026, 1, 2, 9, 0, 0),
            GantryStationId = "g-1", GantrytStation = "G45001",
            GantryTime = new DateTime(2026, 1, 1, 8, 30, 0), FileIds = "file-1",
            OutGantryStationId = "g-2", OutGantrytStation = "G45002",
            OutGantryTime = new DateTime(2026, 1, 2, 8, 0, 0), OutFileIds = "file-2",
            EscapedType = "1", EscapedTypeName = "少轴", EscapedNum = 4,
            IsExcept = "1", ExceptRemark = "核实", ExceptFileIds = "proof",
            CheckStatus = "0", OrgId = "org-1", OrgName = "吉安",
            IsWhite = "0", WhiteRemark = "非白名单", WhiteFileIds = "white-proof",
            RoadCode = "G45", RoadName = "大广", SectionCode = "S01,",
            SectionName = "吉安东", TrackNames = "G45001", TrackId = "track-1",
            TrackJosn = "{\"nodes\":[]}", BackCol1 = "b1", BackCol2 = "b2",
            Status = "0", Sort = 10, EpsId = 20, TenantId = 30, CreateBy = 40,
            CarNoQuery = "A123", ApplyTime1 = "2026-01-01 00:00:00",
            ApplyTime2 = "2026-01-31 23:59:59"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_suspicious t"));
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.escaped_type_name LIKE @escapedTypeName"));
        Assert.That(parts.WhereSql, Does.Contain("t.org_name LIKE @orgName"));
        Assert.That(parts.WhereSql, Does.Contain("t.road_name LIKE @roadName"));
        Assert.That(parts.WhereSql, Does.Contain("t.track_names LIKE @sectionCode"));
        Assert.That(parts.WhereSql, Does.Contain("t.track_names LIKE @sectionName"));
        Assert.That(parts.WhereSql, Does.Contain("t.track_names LIKE @trackNames"));
        Assert.That(parts.WhereSql, Does.Contain("t.car_no LIKE @carNoQuery"));
        Assert.That(parts.WhereSql, Does.Contain("t.in_time >= STR_TO_DATE(@applyTime1"));
        Assert.That(parts.WhereSql, Does.Contain("t.in_time <= STR_TO_DATE(@applyTime2"));
        Assert.That(parts.Parameters["@sectionCode"], Is.EqualTo("%S01%"));
        Assert.That(parts.Parameters["@carNoQuery"], Is.EqualTo("%A123%"));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
        Assert.That(parts.OrderBySql, Is.EqualTo("ORDER BY t.out_time DESC, t.id"));

        var all = CarSuspiciousSqlBuilder.Build(new CarSuspiciousQuery { SectionCode = "all," });
        Assert.That(all.WhereSql, Does.Not.Contain("@sectionCode"));
    }

    /// <summary>验证历史数据改用 car_suspicious_back，且按 ID 以外的安全筛选分页。</summary>
    [Test]
    public void SuspiciousSqlBuilder_UsesHistoryTableExplicitly()
    {
        var parts = CarSuspiciousSqlBuilder.Build(
            new CarSuspiciousQuery { CarNoQuery = "赣A" }, history: true);

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_suspicious_back t"));
        Assert.That(parts.OrderBySql, Is.EqualTo("ORDER BY t.id"));
    }

    /// <summary>验证核实明细的 decimal(19,2) 字段和值都通过命名参数绑定。</summary>
    [Test]
    public void SuspiciousCheckSqlBuilder_UsesMoneyParametersAndDateWindow()
    {
        var parts = CarSuspiciousCheckSqlBuilder.Build(new CarSuspiciousCheckQuery
        {
            Id = "check-1", CarId = "sus-1", CarNo = "赣A12345",
            SuspicousFlag = "1", Attachments = "[1,2]", EscapedType = "1",
            ChargeAmount = 10.25m, TotalAmount = 20.50m, DifAmount = 10.25m,
            ApplyTime1 = "2026-01-01", ApplyTime2 = "2026-01-31"
        });

        Assert.That(parts.FromSql, Is.EqualTo("FROM car_suspicious_check t"));
        Assert.That(parts.WhereSql, Does.Contain("t.del_flag = '0'"));
        Assert.That(parts.WhereSql, Does.Contain("t.charge_amount = @chargeAmount"));
        Assert.That(parts.WhereSql, Does.Contain("t.total_amount = @totalAmount"));
        Assert.That(parts.WhereSql, Does.Contain("t.dif_amount = @difAmount"));
        Assert.That(parts.WhereSql, Does.Contain("t.create_time < DATE_ADD(STR_TO_DATE(@applyTime2"));
        Assert.That(parts.Parameters["@totalAmount"], Is.EqualTo(20.50m));
        Assert.That(parts.WhereSql, Does.Not.Contain("赣A12345"));
    }

    /// <summary>空车牌分页必须变成不可能匹配条件，不允许无意间返回全表。</summary>
    [Test]
    public async Task Service_EmptyPlateQuery_IsNarrowedToNoMatch()
    {
        var repository = new FakeSuspiciousRepository();
        var service = new CarSuspiciousService(repository, new FakeCheckRepository());

        await service.QueryByPlatePageAsync(new CarSuspiciousQuery(), 1, 20);

        Assert.That(repository.LastQuery?.CarNo, Is.EqualTo("-1"));
    }

    /// <summary>验证候选轨迹 JSON 和人工核实金额的数据库容量及 decimal 边界。</summary>
    [Test]
    public async Task Services_RejectOversizedSnapshotsAndInvalidCheckAmounts()
    {
        var suspicious = new CarSuspiciousService(new FakeSuspiciousRepository(), new FakeCheckRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await suspicious.SaveAsync(new CarSuspicious { TrackJosn = new string('x', 16_777_216) }, 100, null, null));

        var checks = new CarSuspiciousCheckService(new FakeCheckRepository());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await checks.SaveAsync(new CarSuspiciousCheck { ChargeAmount = 1.234m }, 100, null, null));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await checks.SaveAsync(new CarSuspiciousCheck { TotalAmount = 100_000_000_000_000_000m }, 100, null, null));
    }

    private sealed class FakeSuspiciousRepository : ICarSuspiciousRepository
    {
        public CarSuspiciousQuery? LastQuery { get; private set; }
        public Task<IReadOnlyList<CarSuspicious>> QueryAsync(CarSuspiciousQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarSuspicious>>([]);
        public Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryPageAsync(
            CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(((IReadOnlyList<CarSuspicious>)[], 0L));
        }
        public Task<CarSuspicious?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarSuspicious?>(null);
        public Task<IReadOnlyList<CarSuspicious>> QueryHistoryAsync(CarSuspiciousQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarSuspicious>>([]);
        public Task<(IReadOnlyList<CarSuspicious> Rows, long Total)> QueryHistoryPageAsync(
            CarSuspiciousQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<CarSuspicious>)[], 0L));
        public Task<CarSuspicious?> FindHistoryByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarSuspicious?>(null);
        public Task<IReadOnlyList<CarSuspicious>> QueryTop10Async(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarSuspicious>>([]);
        public Task<string> SaveAsync(CarSuspicious item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult("suspicious-id");
        public Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }

    private sealed class FakeCheckRepository : ICarSuspiciousCheckRepository
    {
        public Task<IReadOnlyList<CarSuspiciousCheck>> QueryAsync(CarSuspiciousCheckQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarSuspiciousCheck>>([]);
        public Task<(IReadOnlyList<CarSuspiciousCheck> Rows, long Total)> QueryPageAsync(
            CarSuspiciousCheckQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
            Task.FromResult(((IReadOnlyList<CarSuspiciousCheck>)[], 0L));
        public Task<CarSuspiciousCheck?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarSuspiciousCheck?>(null);
        public Task<string> SaveAsync(CarSuspiciousCheck item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult("check-id");
        public Task<int> SoftDeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
        public Task<int> HardDeleteBySuspiciousIdAsync(
            string suspiciousId, DbConnectionContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult(1);
    }
}
