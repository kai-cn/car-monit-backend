using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>基于原 Java carWarningInfo.xlsx 模板导出预警记录和字典标签。</summary>
/// <param name="service">预警记录分页查询应用服务。</param>
/// <param name="dictService">启用状态字典数据服务。</param>
/// <remarks>模板第二行 EasyPOI entitylist 标记中的 t.xxx 属性名作为导出字段依据，避免因列顺序改变造成错位。</remarks>
public sealed class CarWarningInfoExcelService(
    ICarWarningInfoService service,
    ISysDictDataService dictService) : ICarWarningInfoExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private const string ResourceSuffix = "carWarningInfo.xlsx";
    private static readonly Regex FieldPattern = new(@"t\.([A-Za-z][A-Za-z0-9]*)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc/>
    public async Task<CarWarningInfoExcelExport> ExportAsync(
        CarWarningInfoQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(query),
                $"当前筛选命中 {first.Total} 条记录；预警记录模板最多导出 {MaxRows} 条，请缩小筛选范围。");
        }

        var rows = new List<CarWarningInfo>((int)first.Total);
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
            ["CarType"] = await LoadDictionaryAsync("car_type", cancellationToken).ConfigureAwait(false),
            ["CarVehicle"] = await LoadDictionaryAsync("car_vehicle", cancellationToken).ConfigureAwait(false),
            ["PlateColor"] = await LoadDictionaryAsync("plate_color", cancellationToken).ConfigureAwait(false),
            ["EscapedType"] = await LoadDictionaryAsync("escaped_type", cancellationToken).ConfigureAwait(false)
        };

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        var lastColumn = sheet.Row(2).LastCellUsed()?.Address.ColumnNumber
            ?? throw new InvalidDataException("预警记录导出模板缺少数据占位行。");
        var fields = new string[lastColumn];
        for (var column = 1; column <= lastColumn; column++)
        {
            var marker = sheet.Cell(2, column).GetString();
            var match = FieldPattern.Match(marker);
            if (!match.Success)
            {
                throw new InvalidDataException($"预警记录模板第 {column} 列缺少 t.xxx EasyPOI 字段占位符。");
            }
            fields[column - 1] = match.Groups[1].Value;
        }

        var prototype = sheet.Row(2);
        if (rows.Count == 0)
        {
            for (var column = 1; column <= lastColumn; column++)
                prototype.Cell(column).Clear(XLClearOptions.Contents);
        }
        else
        {
            for (var index = 0; index < rows.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowNumber = index + 2;
                var target = sheet.Row(rowNumber);
                if (rowNumber > 2) prototype.CopyTo(target);

                for (var column = 0; column < fields.Length; column++)
                {
                    var property = typeof(CarWarningInfo).GetProperty(
                        fields[column], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    if (property is null)
                    {
                        throw new InvalidDataException(
                            $"预警记录模板字段 {fields[column]} 不存在于 CarWarningInfo 模型。");
                    }

                    var item = rows[index];
                    var value = property.GetValue(item);
                    if (value is null)
                    {
                        value = property.Name switch
                        {
                            "GantryTimeStr" => item.GantryTime,
                            "InTimeStr" => item.InTime,
                            "NextPassTimeStr" => item.NextPassTime,
                            _ => null
                        };
                    }

                    var rendered = RenderValue(value, property.Name, dictionaries);
                    WriteCellValue(target.Cell(column + 1), rendered);
                }
            }
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return new CarWarningInfoExcelExport(stream, $"车辆预警记录_{stamp}.xlsx");
    }

    private async Task<IReadOnlyDictionary<string, string>> LoadDictionaryAsync(
        string type, CancellationToken cancellationToken)
    {
        var rows = await dictService.FindByTypeAsync(type, cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static object RenderValue(
        object? value,
        string propertyName,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> dictionaries)
    {
        if (value is null) return "";

        if (string.Equals(propertyName, "EscapedType", StringComparison.Ordinal) &&
            dictionaries.TryGetValue(propertyName, out var escapedTypeDictionary))
        {
            var labels = (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "")
                .TrimEnd(',')
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(escapedTypeDictionary.ContainsKey)
                .Select(code => escapedTypeDictionary[code]);
            return string.Join(',', labels);
        }

        if (dictionaries.TryGetValue(propertyName, out var dictionary))
        {
            var code = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return dictionary.GetValueOrDefault(code, "");
        }

        return value switch
        {
            DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            decimal amount => amount,
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? "",
            _ => value.ToString() ?? ""
        };
    }

    private static void WriteCellValue(IXLCell cell, object value)
    {
        // ClosedXML 0.105 uses XLCellValue; do not pass boxed object to Value.
        if (value is decimal amount)
        {
            cell.Value = Convert.ToDouble(amount, CultureInfo.InvariantCulture);
            return;
        }

        cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarWarningInfoExcelService).Assembly;
        var name = assembly.GetManifestResourceNames()
            .SingleOrDefault(resource => resource.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的车辆预警记录 XLSX 模板。");
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("无法读取车辆预警记录 XLSX 模板。");
        return new XLWorkbook(stream);
    }
}
