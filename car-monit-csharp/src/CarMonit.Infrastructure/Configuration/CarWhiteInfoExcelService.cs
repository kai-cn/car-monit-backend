using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>按原 Java EasyPOI 模板导出白名单数据和字典标签。</summary>
/// <param name="service">白名单分页查询服务。</param>
/// <param name="dictService">车牌颜色、车型和车种启用字典服务。</param>
/// <remarks>原始模板仅包含六列：车牌颜色、车牌号、车型、车种、轴数、备注；不得增列改变旧前端下载契约。</remarks>
public sealed class CarWhiteInfoExcelService(
    ICarWhiteInfoService service,
    ISysDictDataService dictService) : ICarWhiteInfoExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private const string ResourceSuffix = "carWhiteInfo.xlsx";
    private static readonly string[] Headers = ["车牌颜色", "车牌号", "车型", "车种", "轴数", "备注"];

    /// <inheritdoc/>
    public async Task<CarWhiteInfoExcelExport> ExportAsync(
        CarWhiteInfoQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(query),
                $"当前筛选命中 {first.Total} 条记录；白名单模板最多导出 {MaxRows} 条，请缩小筛选范围。");
        }

        var rows = new List<CarWhiteInfo>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }

        var plateColors = await BuildValueToLabelMapAsync("plate_color", cancellationToken).ConfigureAwait(false);
        var carTypes = await BuildValueToLabelMapAsync("car_type", cancellationToken).ConfigureAwait(false);
        var carVehicles = await BuildValueToLabelMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false);

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        ValidateTemplate(sheet);
        var prototype = sheet.Row(2);
        if (rows.Count == 0)
        {
            for (var column = 1; column <= Headers.Length; column++)
            {
                prototype.Cell(column).Clear(XLClearOptions.Contents);
            }
        }
        else
        {
            for (var index = 0; index < rows.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowNumber = index + 2;
                var row = sheet.Row(rowNumber);
                if (rowNumber > 2)
                {
                    prototype.CopyTo(row);
                }

                var item = rows[index];
                row.Cell(1).Value = Translate(plateColors, item.PlateColor);
                row.Cell(2).Value = item.CarNo ?? "";
                row.Cell(3).Value = Translate(carTypes, item.CarType);
                row.Cell(4).Value = Translate(carVehicles, item.CarVehicle);
                row.Cell(5).Value = item.CarNum?.ToString(CultureInfo.InvariantCulture) ?? "";
                row.Cell(6).Value = item.Remark ?? "";
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return new CarWhiteInfoExcelExport(output, $"车辆白名单_{timestamp}.xlsx");
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarWhiteInfoExcelService).Assembly;
        var name = assembly.GetManifestResourceNames()
            .SingleOrDefault(value => value.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的车辆白名单 XLSX 模板。");
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("无法读取车辆白名单 XLSX 模板。");
        return new XLWorkbook(stream);
    }

    private static void ValidateTemplate(IXLWorksheet sheet)
    {
        for (var index = 0; index < Headers.Length; index++)
        {
            if (!string.Equals(sheet.Cell(1, index + 1).GetString(), Headers[index], StringComparison.Ordinal))
            {
                throw new InvalidDataException("车辆白名单导出模板结构发生变化，请核对 Java carWhiteInfo.xlsx。");
            }
        }

        if (!sheet.Cell(2, 1).GetString().StartsWith("{{$fe:entitylist", StringComparison.Ordinal) ||
            !sheet.Cell(2, 6).GetString().EndsWith("remark}}", StringComparison.Ordinal))
        {
            throw new InvalidDataException("车辆白名单导出模板缺少 EasyPOI entitylist 占位行。");
        }
    }

    private async Task<Dictionary<string, string>> BuildValueToLabelMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await dictService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static string Translate(IReadOnlyDictionary<string, string> map, string? code) =>
        string.IsNullOrWhiteSpace(code) ? "" : map.GetValueOrDefault(code, code);
}
