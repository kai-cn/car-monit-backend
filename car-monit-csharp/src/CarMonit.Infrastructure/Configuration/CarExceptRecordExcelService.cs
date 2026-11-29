using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>按 Java exportCarExcept.xlsx 原模板导出异常流水，保留 3 行分组表头与 21 列字段布局。</summary>
/// <param name="recordService">异常流水双模式分页查询服务。</param>
/// <param name="dictDataService">读取车型、车种及逃费类型启用字典。</param>
/// <remarks>
/// 原 Java 导出在模板占位列中写入 sort、通行信息、车型、车种、逃费类型和金额。
/// 第 J、L、M、O、P、R、S 列原本用 carNoQuery 置空，不得被误写成省内/省外金额。
/// </remarks>
public sealed class CarExceptRecordExcelService(
    ICarExceptRecordService recordService,
    ISysDictDataService dictDataService) : ICarExceptRecordExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private const int HeaderRow = 2;
    private const int PrototypeRow = 4;
    private const string TemplateSuffix = "exportCarExcept.xlsx";

    private static readonly string[] Headers =
    [
        "序号", "出口收费站", "出口时间", "通行PASSID", "车牌", "交易车型", "车种",
        "入口站", "入口时间", "漏交通行费类型", "交易金额", "应交金额", "实际追交金额", "备注"
    ];

    private static readonly string[] Fields =
    [
        "sort", "outStation", "outTimeStr", "passType", "carNo", "carType", "carVehicle",
        "inStation", "inTimeStr", "carNoQuery", "escapedType", "carNoQuery", "carNoQuery",
        "chargeAmount", "carNoQuery", "carNoQuery", "totalAmount", "carNoQuery", "carNoQuery",
        "difAmount", "remark"
    ];

    /// <inheritdoc/>
    public async Task<CarExceptRecordExcelExport> ExportAsync(
        CarExceptRecordQuery query, bool organizationMode = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var firstPage = organizationMode
            ? await recordService.QueryOrganizationPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false)
            : await recordService.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);

        if (firstPage.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query), $"当前筛选命中 {firstPage.Total} 条记录；原 Excel 模板最多支持 {MaxRows} 条，请缩小查询范围。");
        }

        var rows = new List<CarExceptRecord>((int)firstPage.Total);
        rows.AddRange(firstPage.Rows);
        var pageCount = (int)Math.Ceiling(firstPage.Total / (double)PageSize);
        for (var page = 2; page <= pageCount; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = organizationMode
                ? await recordService.QueryOrganizationPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false)
                : await recordService.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }

        var carTypes = await BuildValueToLabelMapAsync("car_type", cancellationToken).ConfigureAwait(false);
        var carVehicles = await BuildValueToLabelMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false);
        var escapedTypes = await BuildValueToLabelMapAsync("escaped_type", cancellationToken).ConfigureAwait(false);

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        ValidateTemplate(sheet);
        var prototype = sheet.Row(PrototypeRow);

        if (rows.Count == 0)
        {
            for (var column = 1; column <= Fields.Length; column++)
            {
                prototype.Cell(column).Clear(XLClearOptions.Contents);
            }
        }
        else
        {
            for (var index = 0; index < rows.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowNumber = PrototypeRow + index;
                var row = sheet.Row(rowNumber);
                if (rowNumber > PrototypeRow)
                {
                    prototype.CopyTo(row);
                }

                var item = rows[index];
                var values = BuildRow(item, index + 1, carTypes, carVehicles, escapedTypes);
                for (var column = 0; column < values.Length; column++)
                {
                    WriteCell(row.Cell(column + 1), values[column]);
                }
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        var namePrefix = organizationMode ? "异常车辆流水_单位" : "异常车辆流水";
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return new CarExceptRecordExcelExport(output, $"{namePrefix}_{timestamp}.xlsx");
    }

    private static object?[] BuildRow(
        CarExceptRecord item,
        int sort,
        IReadOnlyDictionary<string, string> carTypes,
        IReadOnlyDictionary<string, string> carVehicles,
        IReadOnlyDictionary<string, string> escapedTypes)
    {
        var inTime = item.InTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
        var outTime = item.OutTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) ?? "";
        return
        [
            sort,
            item.OutStation ?? "",
            outTime,
            item.PassType ?? "",
            item.CarNo ?? "",
            Translate(carTypes, item.CarType),
            Translate(carVehicles, item.CarVehicle),
            item.InStation ?? "",
            inTime,
            "",
            Translate(escapedTypes, item.EscapedType),
            "",
            "",
            item.ChargeAmount,
            "",
            "",
            item.TotalAmount,
            "",
            "",
            item.DifAmount,
            item.Remark ?? ""
        ];
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarExceptRecordExcelService).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(TemplateSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的异常流水 XLSX 模板。");
        var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("无法读取嵌入的异常流水 XLSX 模板。");
        using (stream)
        {
            return new XLWorkbook(stream);
        }
    }

    private static void ValidateTemplate(IXLWorksheet sheet)
    {
        var expectedTopHeader = "少交高速公路通行费流水明细表";
        if (!string.Equals(sheet.Cell(1, 1).GetString(), expectedTopHeader, StringComparison.Ordinal))
        {
            throw new InvalidDataException("异常流水导出模板标题发生变化，请核对 Java exportCarExcept.xlsx。");
        }

        var expectedHeaders = new Dictionary<int, string>
        {
            [1] = "序号", [2] = "出口收费站", [3] = "出口时间", [4] = "通行PASSID",
            [5] = "车牌", [6] = "交易车型", [7] = "车种", [8] = "入口站", [9] = "入口时间",
            [10] = "漏交通行费类型", [12] = "交易金额", [15] = "应交金额",
            [18] = "实际追交金额", [21] = "备注"
        };

        foreach (var (column, header) in expectedHeaders)
        {
            if (!string.Equals(sheet.Cell(2, column).GetString(), header, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"异常流水导出模板第 {column} 列标题发生变化。");
            }
        }

        var first = sheet.Cell(PrototypeRow, 1).GetString();
        var last = sheet.Cell(PrototypeRow, Fields.Length).GetString();
        if (!first.StartsWith("{{$fe:entitylist", StringComparison.Ordinal) ||
            !last.EndsWith("remark}}", StringComparison.Ordinal))
        {
            throw new InvalidDataException("异常流水导出模板缺少 EasyPOI entitylist 循环占位行。");
        }

        for (var index = 1; index < Fields.Length; index++)
        {
            var marker = sheet.Cell(PrototypeRow, index + 1).GetString();
            if (!marker.Contains($"t.{Fields[index]}", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"异常流水模板第 {index + 1} 列字段映射不正确。");
            }
        }
    }

    private async Task<Dictionary<string, string>> BuildValueToLabelMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await dictDataService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static string Translate(IReadOnlyDictionary<string, string> map, string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "";
        return map.GetValueOrDefault(code, code);
    }

    private static void WriteCell(IXLCell cell, object? value)
    {
        if (value is null)
        {
            cell.Clear(XLClearOptions.Contents);
            return;
        }

        if (value is decimal amount)
        {
            cell.Value = Convert.ToDouble(amount, CultureInfo.InvariantCulture);
            return;
        }

        if (value is int integer)
        {
            cell.Value = integer;
            return;
        }

        cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }
}
