/*
 * @description 以 RuoYi ExcelUtil 注解字段顺序导出轨迹管理记录 XLSX。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies ClosedXML
 */
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>轨迹管理记录 Excel 导出服务。</summary>
/// <param name="service">轨迹管理记录查询服务。</param>
/// <remarks>Java 原逻辑使用 @Excel 注解动态导出而非模板；此实现保持注解字段顺序。</remarks>
public sealed class CarTrackInfoExcelService(ICarTrackInfoService service) : ICarTrackInfoExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private static readonly string[] Headers =
    [
        "车辆id", "车牌号", "经度", "纬度", "设备类型", "设备编号", "车道编号",
        "抓拍时间", "接收时间", "抓拍图片", "管理中心路段id", "管理中心路段名称",
        "行驶轨迹id", "行驶轨迹josn", "备用字段1", "备用字段2", "状态", "备注",
        "经度", "纬度"
    ];

    /// <inheritdoc/>
    public async Task<CarTrackInfoExcelExport> ExportAsync(CarTrackInfoQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows) throw new ArgumentOutOfRangeException(nameof(query), "轨迹管理记录导出最多支持 10000 条，请缩小筛选范围。");
        var rows = new List<CarTrackInfo>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows.AddRange((await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false)).Rows);
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("车辆轨迹");
        for (var column = 1; column <= Headers.Length; column++)
        {
            sheet.Cell(1, column).Value = Headers[column - 1];
            sheet.Cell(1, column).Style.Font.Bold = true;
        }

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = rows[index];
            var values = new object?[]
            {
                item.CarId, item.CarNo, item.Longitude, item.Latitude, item.DeviceType, item.DeviceNo,
                item.LaneNo, item.SnapTime, item.ReceiveTime, item.SnapPic, item.RoadSectionId,
                item.RoadSectionName, item.TrackId, item.TrackJosn, item.BackCol1, item.BackCol2,
                item.Status, item.Remark, item.LongitudeDec, item.LatitudeDec
            };
            for (var column = 0; column < values.Length; column++)
            {
                var cell = sheet.Cell(index + 2, column + 1);
                switch (values[column])
                {
                    case DateTime date: cell.Value = date; break;
                    case decimal number: cell.Value = number; break;
                    default: cell.Value = Convert.ToString(values[column], CultureInfo.InvariantCulture) ?? ""; break;
                }
            }
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(8, 40);
        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        return new CarTrackInfoExcelExport(output,
            "车辆行驶轨迹_" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".xlsx");
    }
}
