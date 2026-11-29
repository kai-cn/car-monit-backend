using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>使用与 RuoYi ExcelUtil 一致的列序导出收费关联记录。</summary>
/// <param name="service">收费记录查询服务。</param>
/// <remarks>原 Java 端使用注解驱动 XLSX 导出，不使用固定模板；本实现保持字段列序并限制最大输出行数。</remarks>
public sealed class CarFeeRecordExcelService(ICarFeeRecordService service) : ICarFeeRecordExcelService
{
    private const int MaxExportRows = 10_000;
    private const int PageSize = 200;
    private static readonly string[] Headers =
    [
        "车辆id", "车牌号", "车型", "车种", "入口站id", "入口站", "入口时间",
        "出口站id", "出口站", "出口时间", "交易类型", "收费金额", "异常流水id",
        "备用字段1", "备用字段2", "状态", "备注"
    ];

    /// <inheritdoc/>
    public async Task<CarFeeRecordExcelExport> ExportAsync(CarFeeRecordQuery query, CancellationToken cancellationToken = default)
    {
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxExportRows)
            throw new ArgumentOutOfRangeException(nameof(query), "筛选结果超过 10000 行，请缩小查询范围。");

        var records = new List<CarFeeRecord>((int)first.Total);
        records.AddRange(first.Rows);
        var pages = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            records.AddRange(result.Rows);
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("收费流水");
        for (var column = 1; column <= Headers.Length; column++)
        {
            sheet.Cell(1, column).Value = Headers[column - 1];
            sheet.Cell(1, column).Style.Font.Bold = true;
        }

        for (var index = 0; index < records.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = records[index];
            var row = index + 2;
            sheet.Cell(row, 1).Value = item.CarId ?? "";
            sheet.Cell(row, 2).Value = item.CarNo ?? "";
            sheet.Cell(row, 3).Value = item.CarType ?? "";
            sheet.Cell(row, 4).Value = item.CarVehicle ?? "";
            sheet.Cell(row, 5).Value = item.InStationId ?? "";
            sheet.Cell(row, 6).Value = item.InStation ?? "";
            sheet.Cell(row, 7).Value = item.InTime?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            sheet.Cell(row, 8).Value = item.OutStationId ?? "";
            sheet.Cell(row, 9).Value = item.OutStation ?? "";
            sheet.Cell(row, 10).Value = item.OutTime?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            sheet.Cell(row, 11).Value = item.ChargeType ?? "";
            if (item.Amount.HasValue) sheet.Cell(row, 12).Value = item.Amount.Value;
            sheet.Cell(row, 13).Value = item.ExceptId ?? "";
            sheet.Cell(row, 14).Value = item.BackCol1 ?? "";
            sheet.Cell(row, 15).Value = item.BackCol2 ?? "";
            sheet.Cell(row, 16).Value = item.Status ?? "";
            sheet.Cell(row, 17).Value = item.Remark ?? "";
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(8, 40);
        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        var fileName = "收费流水数据_" +
            DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".xlsx";
        return new CarFeeRecordExcelExport(output, fileName);
    }
}
