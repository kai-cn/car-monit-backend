/*
 * @description 使用 Java 原始 carSplitRecord.xlsx 模板导出拆分流水，并映射车型、车种与通信标识字典。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies ClosedXML、ISysDictDataService
 */
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Vehicles;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>拆分流水原始模板导出服务。</summary>
/// <param name="service">拆分流水分页查询服务。</param>
/// <param name="dictService">车型、车种、通信标识字典查询服务。</param>
public sealed class CarSplitRecordExcelService(
    ICarSplitRecordService service,
    ISysDictDataService dictService) : ICarSplitRecordExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private const string ResourceSuffix = "carSplitRecord.xlsx";
    private static readonly Regex FieldPattern = new(@"t\.([A-Za-z][A-Za-z0-9]*)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc/>
    public async Task<CarSplitRecordExcelExport> ExportAsync(
        CarSplitRecordQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(query), "拆分流水导出最多支持 10000 行，请缩小筛选范围。");
        }

        var rows = new List<CarSplitRecord>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(result.Rows);
        }

        var dictionaries = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["CarType"] = await LoadValueToLabelMapAsync("car_type", cancellationToken).ConfigureAwait(false),
            ["CarVehicle"] = await LoadValueToLabelMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false),
            ["PassType"] = await LoadValueToLabelMapAsync("pass_type", cancellationToken).ConfigureAwait(false)
        };

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        var lastColumn = sheet.Row(2).LastCellUsed()?.Address.ColumnNumber
            ?? throw new InvalidDataException("拆分流水原始模板缺少 EasyPOI 数据占位行。");
        var fields = new string[lastColumn];
        for (var column = 1; column <= lastColumn; column++)
        {
            var marker = sheet.Cell(2, column).GetString();
            var match = FieldPattern.Match(marker);
            if (!match.Success)
            {
                throw new InvalidDataException($"拆分流水模板第 {column} 列缺少实体属性占位符。");
            }

            fields[column - 1] = match.Groups[1].Value;
            if (typeof(CarSplitRecord).GetProperty(fields[column - 1],
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) is null)
            {
                throw new InvalidDataException($"拆分流水模板字段不存在于 CarSplitRecord：{fields[column - 1]}");
            }
        }

        var prototype = sheet.Row(2);
        if (rows.Count == 0)
        {
            for (var column = 1; column <= lastColumn; column++)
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
                var target = sheet.Row(rowNumber);
                if (rowNumber > 2)
                {
                    prototype.CopyTo(target);
                }

                var item = rows[index];
                for (var column = 0; column < fields.Length; column++)
                {
                    var property = typeof(CarSplitRecord).GetProperty(
                        fields[column], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)!;
                    object? value = property.Name == nameof(CarSplitRecord.CreateTimeStr)
                        ? item.CreateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        : property.GetValue(item);
                    if (dictionaries.TryGetValue(property.Name, out var map) && value is not null)
                    {
                        var code = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                        value = map.GetValueOrDefault(code, "");
                    }

                    var cell = target.Cell(column + 1);
                    switch (value)
                    {
                        case decimal amount:
                            cell.Value = amount;
                            break;
                        case DateTime dateTime:
                            cell.Value = dateTime;
                            break;
                        case long longValue:
                            cell.Value = longValue;
                            break;
                        case int intValue:
                            cell.Value = intValue;
                            break;
                        default:
                            cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                            break;
                    }
                }
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        return new CarSplitRecordExcelExport(
            output,
            "拆分流水数据_" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".xlsx");
    }

    private async Task<IReadOnlyDictionary<string, string>> LoadValueToLabelMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var data = await dictService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return data.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarSplitRecordExcelService).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的 Java 原始 carSplitRecord.xlsx 模板。");
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("无法读取嵌入的 Java 原始 carSplitRecord.xlsx 模板。");
        return new XLWorkbook(stream);
    }
}
