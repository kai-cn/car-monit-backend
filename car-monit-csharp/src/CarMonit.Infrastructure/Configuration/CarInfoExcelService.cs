using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>使用原 Java EasyPOI XLSX 模板完成车辆档案字典翻译、Excel 导出和导入验证。</summary>
/// <param name="carInfoService">车辆档案查询/保存服务。</param>
/// <param name="dictDataService">当前启用字典数据服务。</param>
/// <remarks>
/// 导入列顺序与 Java CarInfoController.initList 一致，字典单元格要求输入标签而不是编码。
/// 导出使用嵌入式 Java carInfo.xlsx 模板的表头和数据行样式，替换其 EasyPOI 行循环占位符。
/// </remarks>
public sealed class CarInfoExcelService(
    ICarInfoService carInfoService,
    ISysDictDataService dictDataService) : ICarInfoExcelService
{
    private const int MaxRows = 10_000;
    private const int MaxErrors = 100;
    private const int PageSize = 200;
    private const string TemplateSuffix = "carInfo.xlsx";
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly string[] Headers =
    [
        "车牌颜色", "车牌号", "车型", "车种", "轴数", "逃费类型", "逃费金额（元）", "备注"
    ];

    private static readonly Regex IntegerPattern = new("^[0-9]*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex DecimalPattern = new("^(-?\\d+)(\\.\\d+)?$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex LoopMarkerPattern = new(@"^t\\.[A-Za-z][A-Za-z0-9]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc/>
    public async Task<CarInfoExcelExport> ExportAsync(
        CarInfo query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var firstPage = await carInfoService.QueryPageAsync(
            query, pageNum: 1, pageSize: PageSize, cancellationToken).ConfigureAwait(false);
        if (firstPage.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(
                nameof(query), $"当前筛选命中 {firstPage.Total} 条记录；模板导出最多支持 {MaxRows} 条，请缩小查询范围。");
        }

        var rows = new List<CarInfo>((int)firstPage.Total);
        rows.AddRange(firstPage.Rows);
        var pageCount = (int)Math.Ceiling(firstPage.Total / (double)PageSize);
        for (var page = 2; page <= pageCount; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = await carInfoService.QueryPageAsync(
                query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }

        var plateColors = await BuildValueToLabelMapAsync("plate_color", cancellationToken).ConfigureAwait(false);
        var carTypes = await BuildValueToLabelMapAsync("car_type", cancellationToken).ConfigureAwait(false);
        var carVehicles = await BuildValueToLabelMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false);
        var escapeTypes = await BuildValueToLabelMapAsync("escaped_type", cancellationToken).ConfigureAwait(false);

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        ValidateTemplateHeader(sheet);
        ValidateTemplateLoopRow(sheet);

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
                row.Cell(6).Value = TranslateMultiValue(escapeTypes, item.EscapedType);
                row.Cell(7).Value = item.EscapedAmount;
                row.Cell(8).Value = item.Remark ?? "";
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return new CarInfoExcelExport(output, $"车辆信息_{timestamp}.xlsx");
    }

    /// <inheritdoc/>
    public async Task<CarInfoExcelImportResult> ImportAsync(
        Stream input, long userId, long? epsId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.CanRead)
        {
            throw new ArgumentException("导入流不可读取。", nameof(input));
        }

        using var workbook = new XLWorkbook(input);
        if (workbook.Worksheets.Count == 0)
        {
            throw new InvalidDataException("导入失败，Excel 文件不包含工作表。");
        }

        var sheet = workbook.Worksheet(1);
        ValidateImportHeader(sheet);
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        var candidates = new List<(int ExcelRow, CarInfo Item)>();
        var errors = new List<CarInfoExcelImportError>();

        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = Enumerable.Range(1, Headers.Length)
                .Select(column => ReadCell(sheet.Cell(rowNumber, column)))
                .ToArray();

            if (values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (string.Equals(values[0], "break", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(values[0], "结束", StringComparison.Ordinal))
            {
                break;
            }

            ValidateRequired(values[0], 0, rowNumber, errors);
            ValidateRequired(values[1], 1, rowNumber, errors);
            ValidateRequired(values[2], 2, rowNumber, errors);
            ValidateRequired(values[5], 5, rowNumber, errors);

            long? carNum = null;
            if (!string.IsNullOrWhiteSpace(values[4]))
            {
                if (!IntegerPattern.IsMatch(values[4]) ||
                    !long.TryParse(values[4], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
                {
                    AddError(errors, rowNumber, 4, "不是正整数");
                }
                else
                {
                    carNum = parsed;
                }
            }

            decimal? escapedAmount = null;
            if (!string.IsNullOrWhiteSpace(values[6]))
            {
                if (!DecimalPattern.IsMatch(values[6]) ||
                    !decimal.TryParse(values[6], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out var amount))
                {
                    AddError(errors, rowNumber, 6, "不是数值");
                }
                else
                {
                    escapedAmount = amount;
                }
            }

            var carNo = NormalizePlate(values[1]);
            if (carNo.Length is < 2 or > 100)
            {
                AddError(errors, rowNumber, 1, "车牌号长度必须在 2 到 100 个字符之间");
            }

            candidates.Add((rowNumber, new CarInfo
            {
                CarNo = carNo,
                CarType = values[2],
                CarVehicle = values[3],
                CarNum = carNum,
                EscapedType = values[5],
                EscapedAmount = escapedAmount,
                PlateColor = values[0],
                Remark = values[7]
            }));

            if (errors.Count >= MaxErrors)
            {
                break;
            }

            if (candidates.Count > MaxRows)
            {
                throw new InvalidDataException($"导入失败，单个工作表最多允许 {MaxRows} 条车辆记录。");
            }
        }

        if (candidates.Count == 0 && errors.Count == 0)
        {
            throw new InvalidDataException("导入失败，模板 Excel 没有数据可以导入，请确定！");
        }

        if (errors.Count > 0)
        {
            return new CarInfoExcelImportResult([], errors);
        }

        var plateColors = await BuildLabelToValueMapAsync("plate_color", cancellationToken).ConfigureAwait(false);
        var carTypes = await BuildLabelToValueMapAsync("car_type", cancellationToken).ConfigureAwait(false);
        var carVehicles = await BuildLabelToValueMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false);
        var escapeTypes = await BuildLabelToValueMapAsync("escaped_type", cancellationToken).ConfigureAwait(false);

        var converted = new List<(int ExcelRow, CarInfo Item)>(candidates.Count);
        foreach (var (excelRow, item) in candidates)
        {
            var originalColor = item.PlateColor ?? "";
            var originalType = item.CarType ?? "";
            var originalVehicle = item.CarVehicle ?? "";
            var originalEscapeType = item.EscapedType ?? "";

            item.PlateColor = TranslateRequired(plateColors, originalColor, "车牌颜色", excelRow, errors);
            item.CarType = TranslateRequired(carTypes, originalType, "车型", excelRow, errors);
            item.CarVehicle = TranslateOptional(carVehicles, originalVehicle, "车种", excelRow, errors);
            item.EscapedType = TranslateEscapedTypes(escapeTypes, originalEscapeType, excelRow, errors);
            converted.Add((excelRow, item));

            if (errors.Count >= MaxErrors)
            {
                break;
            }
        }

        if (errors.Count > 0)
        {
            return new CarInfoExcelImportResult([], errors);
        }

        var savedItems = new List<CarInfo>(converted.Count);
        foreach (var (excelRow, item) in converted)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = await carInfoService.QueryAsync(
                new CarInfo { CarNo = item.CarNo }, cancellationToken).ConfigureAwait(false);
            if (existing.Count > 0)
            {
                item.Id = existing[0].Id;
            }

            try
            {
                var result = await carInfoService.SaveAsync(item, userId, epsId, cancellationToken)
                    .ConfigureAwait(false);
                if (result.Status == CarInfoSaveStatus.DuplicatePlate)
                {
                    AddError(errors, excelRow, 1, "车牌号存在重复，请确定！");
                    break;
                }

                if (result.Status == CarInfoSaveStatus.NotFound)
                {
                    AddError(errors, excelRow, 1, "待更新的车辆档案不存在。");
                    break;
                }

                item.Id = result.Id;
                savedItems.Add(item);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // NOTE: Keep the failing Excel row in the response while preserving already committed row transactions.
                AddError(errors, excelRow, 1, $"写入失败：{exception.GetType().Name}");
                break;
            }
        }

        return new CarInfoExcelImportResult(savedItems, errors);
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarInfoExcelService).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(TemplateSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的车辆信息 XLSX 模板。");
        var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("无法读取嵌入的车辆信息 XLSX 模板。");
        using (stream)
        {
            return new XLWorkbook(stream);
        }
    }

    private static void ValidateTemplateHeader(IXLWorksheet sheet)
    {
        for (var column = 0; column < Headers.Length; column++)
        {
            if (!string.Equals(sheet.Cell(1, column + 1).GetString(), Headers[column], StringComparison.Ordinal))
            {
                throw new InvalidDataException("车辆导出模板结构发生变化，请核对 Java carInfo.xlsx 文件。");
            }
        }
    }

    private static void ValidateTemplateLoopRow(IXLWorksheet sheet)
    {
        var first = sheet.Cell(2, 1).GetString();
        var last = sheet.Cell(2, Headers.Length).GetString();
        if (!first.StartsWith("{{$fe:entitylist", StringComparison.Ordinal) ||
            !last.EndsWith("remark}}", StringComparison.Ordinal))
        {
            throw new InvalidDataException("车辆导出模板缺少 EasyPOI entitylist 占位行。");
        }

        for (var column = 2; column < Headers.Length; column++)
        {
            if (!LoopMarkerPattern.IsMatch(sheet.Cell(2, column).GetString()))
            {
                throw new InvalidDataException($"车辆导出模板第 {column} 个占位字段不正确。");
            }
        }
    }

    private static void ValidateImportHeader(IXLWorksheet sheet)
    {
        for (var column = 0; column < Headers.Length; column++)
        {
            if (!string.Equals(sheet.Cell(1, column + 1).GetString().Trim(), Headers[column], StringComparison.Ordinal))
            {
                throw new InvalidDataException("导入失败，模板不正确，请下载对应的模板！");
            }
        }
    }

    private async Task<Dictionary<string, string>> BuildLabelToValueMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await dictDataService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        var duplicates = rows.GroupBy(item => item.DictLabel, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        if (duplicates.Length > 0)
        {
            throw new InvalidOperationException($"字典 {dictType} 存在重复标签，无法安全导入。");
        }

        return rows.ToDictionary(item => item.DictLabel, item => item.DictValue, StringComparer.Ordinal);
    }

    private async Task<Dictionary<string, string>> BuildValueToLabelMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await dictDataService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static string TranslateRequired(
        IReadOnlyDictionary<string, string> map, string label, string column,
        int rowNumber, ICollection<CarInfoExcelImportError> errors)
    {
        if (map.TryGetValue(label.Trim(), out var value))
        {
            return value;
        }

        AddError(errors, rowNumber, Array.IndexOf(Headers, column), $"{label} {column}不存在，请在字典菜单维护！");
        return "";
    }

    private static string? TranslateOptional(
        IReadOnlyDictionary<string, string> map, string label, string column,
        int rowNumber, ICollection<CarInfoExcelImportError> errors)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        return TranslateRequired(map, label, column, rowNumber, errors);
    }

    private static string TranslateEscapedTypes(
        IReadOnlyDictionary<string, string> map, string raw, int rowNumber,
        ICollection<CarInfoExcelImportError> errors)
    {
        var result = new List<string>();
        foreach (var label in raw.Replace('，', ',')
                     .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (map.TryGetValue(label, out var value))
            {
                result.Add(value);
            }
            else
            {
                AddError(errors, rowNumber, 5, $"{label} 逃费类型不存在，请在字典菜单维护！");
            }
        }

        return string.Join(',', result);
    }

    private static void ValidateRequired(
        string value, int column, int rowNumber, ICollection<CarInfoExcelImportError> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            AddError(errors, rowNumber, column, "不能为空");
        }
    }

    private static void AddError(
        ICollection<CarInfoExcelImportError> errors, int rowNumber, int column, string message)
    {
        if (errors.Count < MaxErrors && column >= 0)
        {
            errors.Add(new CarInfoExcelImportError(rowNumber, Headers[column], message));
        }
    }

    private static string ReadCell(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return "";
        }

        return cell.GetFormattedString(CultureInfo.InvariantCulture).Trim();
    }

    private static string NormalizePlate(string value) =>
        new(value.Where(character => !char.IsWhiteSpace(character)).ToArray());

    private static string Translate(IReadOnlyDictionary<string, string> map, string? code) =>
        string.IsNullOrWhiteSpace(code) ? "" : map.GetValueOrDefault(code, code);

    private static string TranslateMultiValue(
        IReadOnlyDictionary<string, string> map, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "";
        }

        return string.Join(',', raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(map.ContainsKey)
            .Select(value => map[value]));
    }
}
