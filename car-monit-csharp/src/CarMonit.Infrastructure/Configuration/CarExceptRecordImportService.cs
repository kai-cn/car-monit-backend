using System.Globalization;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现 Java CarExceptRecordController.doImport 的多级表头校验、字典转换和按车牌/入口时间 upsert。</summary>
/// <param name="recordService">异常流水查询与保存业务服务。</param>
/// <param name="carInfoService">车辆档案查询及新增业务服务。</param>
/// <param name="dictDataService">车型转换、车牌颜色和逃费类型字典。</param>
/// <param name="tollLookup">ODS 收费站名称和内部收费站编码映射。</param>
/// <param name="logger">导入写入阶段诊断日志。</param>
/// <remarks>
/// Java 导入按 22 个逻辑列处理，索引 0、11、12、14、15、17、18、19、21 为显示/汇总列不映射实体。
/// 实际数据从 Excel 第 4 行开始；成功校验后，先补建缺失车辆，再按车牌加入口时间更新/新增异常流水。
/// </remarks>
public sealed class CarExceptRecordImportService(
    ICarExceptRecordService recordService,
    ICarInfoService carInfoService,
    ISysDictDataService dictDataService,
    IOdsSzdnTollLookup tollLookup,
    ILogger<CarExceptRecordImportService> logger) : ICarExceptRecordImportService
{
    private const int FirstDataRow = 4;
    private const int LogicalColumnCount = 22;
    private const int MaxErrors = 100;
    private const int MaxRows = 10_000;
    private const long MaxFileBytes = 10 * 1024 * 1024;

    private static readonly int[] IgnoredColumns = [0, 11, 12, 14, 15, 17, 18, 19, 21];
    private static readonly Regex DecimalPattern = new(
        "^(-?\\d+)(\\.\\d+)?$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex DateTimePattern = new(
        "^\\d{4}-\\d{2}-\\d{2} \\d{2}:\\d{2}:\\d{2}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] SecondLevelHeaders =
    [
        "序号", "出口收费站", "出口时间", "通行PASSID", "车牌", "交易车型", "车种", "入口站",
        "入口时间", "漏交通行费类型", "", "交易金额", "", "", "应交金额", "", "",
        "实际追交金额", "", "", "备注"
    ];

    private static readonly string[] ThirdLevelHeaders =
    [
        "", "", "", "", "", "", "", "", "", "一级类型", "二级类型", "省内", "省外", "小计",
        "省内", "省外", "小计", "省内", "省外", "小计", ""
    ];

    private static readonly string[] LogicalFields =
    [
        "", "outStation", "outTime", "passType", "carNo", "carType", "carVehicle",
        "inStation", "inTime", "backCol1", "escapedType", "", "", "chargeAmount",
        "", "", "totalAmount", "", "", "", "remark", ""
    ];

    private static readonly string[] LogicalHeaders =
    [
        "序号", "出口收费站", "出口时间", "通行PASSID", "车牌", "交易车型", "车种", "入口站",
        "入口时间", "漏交通行费类型", "逃费类型", "交易金额", "", "收费金额", "应交金额", "",
        "应缴金额", "实际追交金额", "", "", "备注", ""
    ];

    /// <inheritdoc/>
    public async Task<CarExceptRecordImportResult> ImportAsync(
        Stream input, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.CanRead) throw new ArgumentException("导入文件流不可读取。", nameof(input));
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        using var workbook = new XLWorkbook(input);
        if (workbook.Worksheets.Count == 0)
            throw new InvalidDataException("导入失败，Excel 文件不包含工作表。");

        var sheet = workbook.Worksheet(1);
        ValidateHeaders(sheet);

        var rows = ReadCandidateRows(sheet, cancellationToken);
        if (rows.Count == 0)
            throw new InvalidDataException("导入失败，模板 Excel 没有数据可以导入，请确定！");

        var errors = new List<CarExceptRecordImportError>();
        var parsed = ParseAndValidate(rows, errors);
        if (errors.Count > 0)
            return new CarExceptRecordImportResult([], errors);

        var carTypeMap = await BuildLabelToValueMapAsync("car_type_change", cancellationToken).ConfigureAwait(false);
        var escapedTypeMap = await BuildLabelToValueMapAsync("escaped_type", cancellationToken).ConfigureAwait(false);
        var plateColorMap = await BuildLabelToValueMapAsync("plate_color", cancellationToken).ConfigureAwait(false);
        var tollMap = await tollLookup.GetTollNameToCodeAsync(cancellationToken).ConfigureAwait(false);
        var existingCars = await carInfoService.QueryAsync(new CarInfo(), cancellationToken).ConfigureAwait(false);
        var carMap = existingCars
            .Where(item => !string.IsNullOrWhiteSpace(item.CarNo))
            .GroupBy(item => NormalizePlate(item.CarNo), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var missingCars = new Dictionary<string, CarInfo>(StringComparer.Ordinal);
        foreach (var parsedRow in parsed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ConvertDictionaryAndCarFields(
                parsedRow, carTypeMap, escapedTypeMap, plateColorMap, tollMap, errors);

            if (string.IsNullOrWhiteSpace(parsedRow.Item.CarNo))
                continue;

            if (carMap.TryGetValue(parsedRow.Item.CarNo, out var existing))
            {
                parsedRow.Item.CarId = existing.Id;
                parsedRow.Item.CarNum = existing.CarNum is >= int.MinValue and <= int.MaxValue
                    ? (int?)existing.CarNum
                    : null;
            }
            else
            {
                if (!missingCars.ContainsKey(parsedRow.Item.CarNo))
                {
                    missingCars.Add(parsedRow.Item.CarNo, new CarInfo
                    {
                        CarNo = parsedRow.Item.CarNo,
                        PlateColor = parsedRow.PlateColorCode,
                        CarType = parsedRow.Item.CarType,
                        CarVehicle = parsedRow.Item.CarVehicle
                    });
                }
            }

            if (errors.Count >= MaxErrors)
                break;
        }

        if (errors.Count > 0)
            return new CarExceptRecordImportResult([], errors);

        var createdCars = new Dictionary<string, CarInfo>(StringComparer.Ordinal);
        foreach (var (carNo, car) in missingCars)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var saveResult = await carInfoService.SaveAsync(car, userId, epsId, cancellationToken)
                .ConfigureAwait(false);

            if (saveResult.Status == CarInfoSaveStatus.Saved && !string.IsNullOrWhiteSpace(saveResult.Id))
            {
                car.Id = saveResult.Id;
                createdCars[carNo] = car;
            }
            else
            {
                // Concurrent vehicle creation is rare, but re-query once so the import can reuse the winner.
                var reloaded = await carInfoService.QueryAsync(new CarInfo { CarNo = carNo }, cancellationToken)
                    .ConfigureAwait(false);
                if (reloaded.Count > 0)
                {
                    createdCars[carNo] = reloaded[0];
                }
                else
                {
                    errors.Add(new CarExceptRecordImportError(
                        FirstDataRow, "车牌", $"车牌 {carNo} 对应车辆档案创建失败。"));
                    break;
                }
            }
        }

        if (errors.Count > 0)
            return new CarExceptRecordImportResult([], errors);

        foreach (var parsedRow in parsed)
        {
            if (carMap.TryGetValue(parsedRow.Item.CarNo ?? "", out var currentCar))
            {
                parsedRow.Item.CarId = currentCar.Id;
                parsedRow.Item.CarNum = currentCar.CarNum is >= int.MinValue and <= int.MaxValue
                    ? (int?)currentCar.CarNum
                    : null;
            }
            else if (createdCars.TryGetValue(parsedRow.Item.CarNo ?? "", out var newCar))
            {
                parsedRow.Item.CarId = newCar.Id;
                parsedRow.Item.CarNum = newCar.CarNum is >= int.MinValue and <= int.MaxValue
                    ? (int?)newCar.CarNum
                    : null;
            }
        }

        var imported = new List<CarExceptRecord>(parsed.Count);
        foreach (var parsedRow in parsed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = parsedRow.Item;
            item.DifAmount = item.TotalAmount!.Value - item.ChargeAmount!.Value;

            var existing = await recordService.QueryAsync(
                new CarExceptRecordQuery { CarNo = item.CarNo, InTime = item.InTime },
                cancellationToken).ConfigureAwait(false);
            if (existing.Count > 0)
                item.Id = existing[0].Id;

            try
            {
                var result = await recordService.SaveAsync(item, userId, epsId, tenantId, cancellationToken)
                    .ConfigureAwait(false);

                if (result.Status == CarExceptRecordSaveStatus.TimeOverlap)
                {
                    AddError(errors, parsedRow.ExcelRow, "入口时间", "录入区间时间重复！");
                    break;
                }

                if (result.Status == CarExceptRecordSaveStatus.NotFound)
                {
                    AddError(errors, parsedRow.ExcelRow, "车牌", "待更新的异常流水不存在。");
                    break;
                }

                item.Id = result.Id;
                imported.Add(item);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "导入异常流水在 Excel 第 {ExcelRow} 行写入失败。", parsedRow.ExcelRow);
                AddError(errors, parsedRow.ExcelRow, "车牌", $"写入失败：{exception.GetType().Name}");
                break;
            }
        }

        return errors.Count > 0
            ? new CarExceptRecordImportResult(imported, errors)
            : new CarExceptRecordImportResult(imported, []);
    }

    private static List<ParsedImportRow> ReadCandidateRows(
        IXLWorksheet sheet, CancellationToken cancellationToken)
    {
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? FirstDataRow - 1;
        var result = new List<ParsedImportRow>();
        for (var rowNumber = FirstDataRow; rowNumber <= lastRow; rowNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = new string[LogicalColumnCount];
            for (var column = 0; column < LogicalColumnCount; column++)
            {
                values[column] = IgnoredColumns.Contains(column)
                    ? ""
                    : ReadCell(sheet.Cell(rowNumber, column + 1));
            }

            var dataValues = values.Where((_, index) => !IgnoredColumns.Contains(index)).ToArray();
            if (dataValues.All(string.IsNullOrWhiteSpace))
                continue;

            if (string.Equals(values[0], "break", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(values[0], "结束", StringComparison.Ordinal))
                break;

            // A raw EasyPOI prototype row is not an import data row.
            if (dataValues.All(value =>
                    string.IsNullOrWhiteSpace(value) ||
                    value.StartsWith("t.", StringComparison.Ordinal) ||
                    value.StartsWith("{{$fe:", StringComparison.Ordinal)))
                continue;

            result.Add(ParseRow(rowNumber, values));
            if (result.Count > MaxRows)
                throw new InvalidDataException($"导入失败，单次最多允许 {MaxRows} 条异常流水。");
        }

        return result;
    }

    private static ParsedImportRow ParseRow(int rowNumber, IReadOnlyList<string> values)
    {
        var item = new CarExceptRecord
        {
            OutStation = values[1],
            OutTime = ParseDateTimeOrNull(values[2]),
            PassType = values[3],
            CarNo = values[4],
            CarType = values[5],
            CarVehicle = values[6],
            InStation = values[7],
            InTime = ParseDateTimeOrNull(values[8]),
            BackCol1 = values[9],
            EscapedType = values[10],
            ChargeAmount = ParseDecimalOrNull(values[13]),
            TotalAmount = ParseDecimalOrNull(values[16]),
            Remark = values[20]
        };

        return new ParsedImportRow(rowNumber, item, "");
    }

    private static List<ParsedImportRow> ParseAndValidate(
        IReadOnlyList<ParsedImportRow> rows,
        ICollection<CarExceptRecordImportError> errors)
    {
        var result = new List<ParsedImportRow>(rows.Count);
        foreach (var row in rows)
        {
            var rawValues = row.Item;
            ValidateRequired(rawValues.OutTime, row.ExcelRow, "出口时间", errors);
            ValidateRequired(rawValues.CarNo, row.ExcelRow, "车牌", errors);
            ValidateRequired(rawValues.InTime, row.ExcelRow, "入口时间", errors);
            ValidateRequired(rawValues.EscapedType, row.ExcelRow, "二级类型", errors);
            ValidateRequired(rawValues.ChargeAmount, row.ExcelRow, "收费金额", errors);
            ValidateRequired(rawValues.TotalAmount, row.ExcelRow, "应缴金额", errors);

            if (rawValues.OutTime is null && !string.IsNullOrWhiteSpace(row.Item.CarNo))
                AddError(errors, row.ExcelRow, "出口时间", "日期格式（年月日时分秒）不正确");
            if (rawValues.InTime is null && !string.IsNullOrWhiteSpace(row.Item.CarNo))
                AddError(errors, row.ExcelRow, "入口时间", "日期格式（年月日时分秒）不正确");

            if (rawValues.ChargeAmount is null && !string.IsNullOrWhiteSpace(row.Item.CarNo))
                AddError(errors, row.ExcelRow, "收费金额", "不是小数");
            if (rawValues.TotalAmount is null && !string.IsNullOrWhiteSpace(row.Item.CarNo))
                AddError(errors, row.ExcelRow, "应缴金额", "不是小数");

            var normalizedPlate = NormalizePlate(rawValues.CarNo);
            if (normalizedPlate.Length is < 2 or > 100)
                AddError(errors, row.ExcelRow, "车牌", "车牌号长度必须在 2 到 100 个字符之间");

            result.Add(row with { Item = row.Item with { CarNo = normalizedPlate } });

            if (errors.Count >= MaxErrors)
                break;
        }

        return result;
    }

    private void ConvertDictionaryAndCarFields(
        ParsedImportRow row,
        IReadOnlyDictionary<string, string> carTypeMap,
        IReadOnlyDictionary<string, string> escapedTypeMap,
        IReadOnlyDictionary<string, string> plateColorMap,
        IReadOnlyDictionary<string, string> tollMap,
        ICollection<CarExceptRecordImportError> errors)
    {
        var item = row.Item;
        var typeLabel = item.CarType ?? "";
        if (carTypeMap.TryGetValue(typeLabel, out var typeCode))
            item.CarType = typeCode;

        item.CarVehicle = CarExceptRecordImportRules.MapCarVehicle(item.CarType);

        var escapedLabel = item.EscapedType ?? "";
        if (escapedTypeMap.TryGetValue(escapedLabel, out var escapedCode))
        {
            item.EscapedType = escapedCode;
        }
        else
        {
            AddError(errors, row.ExcelRow, "二级类型", $"{escapedLabel} 逃费类型不存在，请在字典菜单维护！");
        }

        var plate = CarExceptRecordImportRules.SplitPlateColor(item.CarNo);
        item.CarNo = plate.CarNo;
        var plateColor = plate.PlateColorLabel;
        if (plateColorMap.TryGetValue(plateColor, out var plateColorCode))
            plateColor = plateColorCode;
        row.PlateColorCode = plateColor;

        if (!string.IsNullOrWhiteSpace(item.InStation) && tollMap.TryGetValue(item.InStation.Trim(), out var inCode))
            item.InStationId = inCode;
        if (!string.IsNullOrWhiteSpace(item.OutStation) && tollMap.TryGetValue(item.OutStation.Trim(), out var outCode))
            item.OutStationId = outCode;
    }

    private async Task<Dictionary<string, string>> BuildLabelToValueMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var rows = await dictDataService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(item => item.DictLabel, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().DictValue, StringComparer.Ordinal);
    }

    private static void ValidateHeaders(IXLWorksheet sheet)
    {
        if (sheet.LastColumnUsed()?.ColumnNumber() < SecondLevelHeaders.Length)
            throw new InvalidDataException("导入失败，模板列数不足，请下载对应模板。");

        for (var column = 0; column < SecondLevelHeaders.Length; column++)
        {
            var second = ReadCell(sheet.Cell(2, column + 1));
            if (!string.Equals(second, SecondLevelHeaders[column], StringComparison.Ordinal))
                throw new InvalidDataException("导入失败，模板不正确，请下载对应的模板！");

            var third = ReadCell(sheet.Cell(3, column + 1));
            if (!string.Equals(third, ThirdLevelHeaders[column], StringComparison.Ordinal))
                throw new InvalidDataException("导入失败，第三行多级表头不正确，请下载对应的模板！");
        }
    }

    private static string ReadCell(IXLCell cell) =>
        cell.IsEmpty() ? "" : cell.GetFormattedString(CultureInfo.InvariantCulture).Trim();

    private static DateTime? ParseDateTimeOrNull(string value)
    {
        if (!DateTimePattern.IsMatch(value)) return null;
        return DateTime.TryParseExact(
            value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var result)
            ? DateTime.SpecifyKind(result, DateTimeKind.Unspecified)
            : null;
    }

    private static decimal? ParseDecimalOrNull(string value)
    {
        if (!DecimalPattern.IsMatch(value)) return null;
        return decimal.TryParse(
            value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    private static string NormalizePlate(string? value) =>
        new((value ?? "").Where(character => !char.IsWhiteSpace(character)).ToArray());

    private static void ValidateRequired<T>(
        T? value, int rowNumber, string columnName, ICollection<CarExceptRecordImportError> errors)
        where T : struct
    {
        if (!value.HasValue)
            AddError(errors, rowNumber, columnName, "不能为空");
    }

    private static void ValidateRequired(
        string? value, int rowNumber, string columnName, ICollection<CarExceptRecordImportError> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
            AddError(errors, rowNumber, columnName, "不能为空");
    }

    private static void AddError(
        ICollection<CarExceptRecordImportError> errors, int rowNumber, string columnName, string message)
    {
        if (errors.Count < MaxErrors)
            errors.Add(new CarExceptRecordImportError(rowNumber, columnName, message));
    }

    private sealed record ParsedImportRow(int ExcelRow, CarExceptRecord Item, string PlateColorCode);
}
