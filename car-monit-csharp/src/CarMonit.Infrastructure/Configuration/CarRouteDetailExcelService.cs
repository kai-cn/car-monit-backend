using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>使用与 RuoYi ExcelUtil 一致的实体字段顺序导出常用路线明细。</summary>
/// <param name="service">路线明细分页服务。</param>
/// <remarks>导出的是 car_route_detail 管理快照，不从轨迹事实表重新计算最后/下一次通行点。</remarks>
public sealed class CarRouteDetailExcelService(ICarRouteDetailService service) : ICarRouteDetailExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private static readonly string[] Headers =
    [
        "路线d", "车辆id", "车牌号", "数据来源(1?架抓拍2收费站抓拍)3服务区抓拍)4省界抓拍)",
        "来源名称", "最后通行时间", "最后通行图片", "最后通行类型(1?架2收费拍)3服务区)",
        "最后通行地址", "最后通行经度", "最后通行维度", "⾏驶⽅向(1上行2下行3未知)",
        "管理中心路段id", "管理中心路段名称", "预计下一个通行时间", "预计下一个通行类型",
        "预计下一个通行地址", "预计下一个通行经度", "预计下一个通行维度",
        "管理中心id", "管理中心名称", "备用字段1", "备用字段2", "状态", "备注"
    ];

    /// <inheritdoc/>
    public async Task<CarRouteDetailExcelExport> ExportAsync(CarRouteDetailQuery query, CancellationToken cancellationToken = default)
    {
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
            throw new ArgumentOutOfRangeException(nameof(query), "路线明细导出最多支持 10000 条，请缩小筛选范围。");

        var rows = new List<CarRouteDetail>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("常用路线明细");
        for (var col = 1; col <= Headers.Length; col++)
        {
            sheet.Cell(1, col).Value = Headers[col - 1];
            sheet.Cell(1, col).Style.Font.Bold = true;
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var item = rows[index];
            var row = index + 2;
            var values = new object?[]
            {
                item.RouteId,item.CarId,item.CarNo,item.DataSource,item.DataSourceName,
                item.LastPassTime?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),item.LastPassPicture,
                item.LastPassType,item.LastPassAddress,item.LastPassLongitude,item.LastPassLatitude,
                item.LastPassCardirection,item.RoadSectionId,item.RoadSectionName,
                item.NextPassTime?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),item.NextPassType,
                item.NextPassAddress,item.NextPassLongitude,item.NextPassLatitude,item.OrgId,item.OrgName,
                item.BackCol1,item.BackCol2,item.Status,item.Remark
            };
            for (var col = 0; col < values.Length; col++)
                sheet.Cell(row, col + 1).Value = Convert.ToString(values[col], CultureInfo.InvariantCulture) ?? "";
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents(8, 40);
        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        return new CarRouteDetailExcelExport(output, "常用路线明细数据_" +
            DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".xlsx");
    }
}
