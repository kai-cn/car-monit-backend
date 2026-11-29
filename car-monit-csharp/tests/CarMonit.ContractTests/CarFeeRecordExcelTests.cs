using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using CarMonit.Infrastructure.Configuration;
using ClosedXML.Excel;
using NUnit.Framework;

namespace CarMonit.ContractTests;

/// <summary>验证收费关联记录 XLSX 导出的列序和日期内容。</summary>
[TestFixture]
public sealed class CarFeeRecordExcelTests
{
    /// <summary>工作簿表头保持 Java CarFeeRecord 的 Excel 注解字段顺序。</summary>
    [Test]
    public async Task ExportAsync_WritesExpectedColumnOrderAndValues()
    {
        var service = new CarFeeRecordExcelService(new FakeService());
        var file = await service.ExportAsync(new CarFeeRecordQuery());
        using (file.Content)
        using (var workbook = new XLWorkbook(file.Content))
        {
            var sheet = workbook.Worksheet(1);
            Assert.That(sheet.Cell(1, 1).GetString(), Is.EqualTo("车辆id"));
            Assert.That(sheet.Cell(1, 7).GetString(), Is.EqualTo("入口时间"));
            Assert.That(sheet.Cell(1, 17).GetString(), Is.EqualTo("备注"));
            Assert.That(sheet.Cell(2, 2).GetString(), Is.EqualTo("赣A12345"));
            Assert.That(sheet.Cell(2, 7).GetString(), Is.EqualTo("2026-01-01"));
        }
    }

    private sealed class FakeService : ICarFeeRecordService
    {
        public Task<IReadOnlyList<CarFeeRecord>> QueryAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CarFeeRecord>>([]);

        public Task<(IReadOnlyList<CarFeeRecord> Rows, long Total)> QueryPageAsync(
            CarFeeRecordQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CarFeeRecord> rows = pageNum == 1
                ? [new CarFeeRecord
                {
                    Id = "fee-1", CarId = "car-1", CarNo = "赣A12345", InTime = new DateOnly(2026, 1, 1),
                    OutTime = new DateOnly(2026, 1, 2), ExceptId = "ex-1", ChargeType = "1",
                    Amount = 12.50m, Status = "0", Remark = "test"
                }]
                : [];
            return Task.FromResult((rows, 1L));
        }

        public Task<CarFeeRecord?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CarFeeRecord?>(null);

        public Task<string> SaveAsync(CarFeeRecord item, long userId, long? epsId, long? tenantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(item.Id ?? "fee-1");

        public Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult(ids.Count);
    }
}
