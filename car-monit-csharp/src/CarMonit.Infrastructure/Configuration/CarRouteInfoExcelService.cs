/*
 * @description 使用 Java 原始 carRouterInfo.xlsx EasyPOI 模板导出常用路线主档。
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

/// <summary>常用路线原始模板导出服务。</summary>
/// <param name="service">路线主档分页查询服务。</param>
/// <param name="dictService">车型与车种字典数据服务。</param>
/// <remarks>先按模板 entitylist 行读取字段顺序，再反射填充；不重新排列表头，不生成替代模板。</remarks>
public sealed class CarRouteInfoExcelService(
    ICarRouteInfoService service,
    ISysDictDataService dictService) : ICarRouteInfoExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 10_000;
    private const string ResourceSuffix = "carRouterInfo.xlsx";
    private static readonly Regex FieldPattern = new(@"t\.([A-Za-z][A-Za-z0-9]*)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc/>
    public async Task<CarRouteInfoExcelExport> ExportAsync(
        CarRouteInfoQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(query),
                "常用路线导出最多支持 10000 条记录，请缩小筛选范围。");
        }

        var rows = new List<CarRouteInfo>((int)first.Total);
        rows.AddRange(first.Rows);
        var pageCount = (int)Math.Ceiling(first.Total / (double)PageSize);
        for (var page = 2; page <= pageCount; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await service.QueryPageAsync(query, page, PageSize, cancellationToken).ConfigureAwait(false);
            rows.AddRange(result.Rows);
        }

        var dictionaries = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            ["CarType"] = await LoadValueToLabelMapAsync("car_type", cancellationToken).ConfigureAwait(false),
            ["CarVehicle"] = await LoadValueToLabelMapAsync("car_vehicle", cancellationToken).ConfigureAwait(false)
        };

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        var lastColumn = sheet.Row(2).LastCellUsed()?.Address.ColumnNumber
            ?? throw new InvalidDataException("常用路线原始模板缺少 EasyPOI 数据占位行。");
        var fields = new string[lastColumn];
        for (var column = 1; column <= lastColumn; column++)
        {
            var marker = sheet.Cell(2, column).GetString();
            var match = FieldPattern.Match(marker);
            if (!match.Success)
            {
                throw new InvalidDataException($"常用路线模板第 {column} 列缺少实体属性占位符。");
            }

            fields[column - 1] = match.Groups[1].Value;
            if (typeof(CarRouteInfo).GetProperty(fields[column - 1],
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) is null)
            {
                throw new InvalidDataException($"常用路线模板字段不存在于 CarRouteInfo：{fields[column - 1]}");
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
                    var property = typeof(CarRouteInfo).GetProperty(
                        fields[column], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)!;
                    var value = property.Name == nameof(CarRouteInfo.CreateTimeStr)
                        ? item.CreateTime?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        : property.GetValue(item);
                    if (dictionaries.TryGetValue(property.Name, out var map) && value is not null)
                    {
                        var code = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                        value = map.GetValueOrDefault(code, "");
                    }

                    var cell = target.Cell(column + 1);
                    if (value is long number)
                    {
                        cell.Value = number;
                    }
                    else if (value is int integer)
                    {
                        cell.Value = integer;
                    }
                    else
                    {
                        cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
                    }
                }
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        return new CarRouteInfoExcelExport(
            output,
            "常用路线_" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".xlsx");
    }

    private async Task<IReadOnlyDictionary<string, string>> LoadValueToLabelMapAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var values = await dictService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return values.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarRouteInfoExcelService).Assembly;
        var name = assembly.GetManifestResourceNames()
            .SingleOrDefault(resource => resource.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的 Java 原始 carRouterInfo.xlsx 模板。");
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("无法读取嵌入的 Java 原始 carRouterInfo.xlsx 模板。");
        return new XLWorkbook(stream);
    }
}
