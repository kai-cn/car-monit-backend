using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Audit;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>基于原 Java EasyPOI queryLog.xlsx 模板导出查询审计记录。</summary>
/// <param name="service">查询日志分页查询服务。</param>
/// <param name="dictService">模块菜单和模块功能启用字典。</param>
/// <remarks>模板第二行 EasyPOI entitylist 标记决定字段顺序，导出按该标记反射实体属性，避免列顺序漂移。</remarks>
public sealed class CarQueryLogExcelService(
    ICarQueryLogService service,
    ISysDictDataService dictService) : ICarQueryLogExcelService
{
    private const int PageSize = 200;
    private const int MaxRows = 1_000;
    private const string ResourceSuffix = "queryLog.xlsx";
    private static readonly Regex FieldPattern = new(@"t\.([A-Za-z][A-Za-z0-9]*)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <inheritdoc/>
    public async Task<CarQueryLogExcelExport> ExportAsync(
        CarQueryLogQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var first = await service.QueryPageAsync(query, 1, PageSize, cancellationToken).ConfigureAwait(false);
        if (first.Total > MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(query),
                "查询日志导出最多支持 1000 条记录；查询条件文本可能较大，请缩小筛选范围。");
        }

        var rows = new List<CarQueryLog>((int)first.Total);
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
            ["ModelType"] = await LoadDictionaryAsync("model_type", cancellationToken).ConfigureAwait(false),
            ["MenuPoint"] = await LoadDictionaryAsync("menu_point", cancellationToken).ConfigureAwait(false)
        };

        using var workbook = OpenTemplate();
        var sheet = workbook.Worksheet(1);
        var lastColumn = sheet.Row(2).LastCellUsed()?.Address.ColumnNumber
            ?? throw new InvalidDataException("查询日志导出模板缺少数据占位行.");
        var fields = new string[lastColumn];
        for (var column = 1; column <= lastColumn; column++)
        {
            var marker = sheet.Cell(2, column).GetString();
            var match = FieldPattern.Match(marker);
            if (!match.Success)
                throw new InvalidDataException("查询日志模板第 " + column + " 列缺少 EasyPOI 属性占位符。");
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
                var targetRowNumber = index + 2;
                var target = sheet.Row(targetRowNumber);
                if (targetRowNumber > 2) prototype.CopyTo(target);
                var item = rows[index];

                for (var column = 0; column < fields.Length; column++)
                {
                    var property = typeof(CarQueryLog).GetProperty(
                        fields[column], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    if (property is null)
                        throw new InvalidDataException("查询日志模板字段不存在于模型：" + fields[column]);

                    var value = property.GetValue(item);
                    if (value is null)
                    {
                        value = property.Name switch
                        {
                            "CreateTimeStr" => item.CreateTime,
                            _ => null
                        };
                    }

                    WriteValue(target.Cell(column + 1), RenderValue(value, property.Name, dictionaries));
                }
            }
        }

        var output = new MemoryStream();
        workbook.SaveAs(output);
        output.Position = 0;
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        return new CarQueryLogExcelExport(output, "查询日志_" + stamp + ".xlsx");
    }

    private async Task<IReadOnlyDictionary<string, string>> LoadDictionaryAsync(
        string dictType, CancellationToken cancellationToken)
    {
        var data = await dictService.FindByTypeAsync(dictType, cancellationToken).ConfigureAwait(false);
        return data.GroupBy(item => item.DictValue, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DictLabel, StringComparer.Ordinal);
    }

    private static object RenderValue(
        object? value, string propertyName,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> dictionaries)
    {
        if (value is null) return "";
        if (dictionaries.TryGetValue(propertyName, out var map))
        {
            var code = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            return map.GetValueOrDefault(code, "");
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

    private static void WriteValue(IXLCell cell, object value)
    {
        if (value is decimal amount)
        {
            cell.Value = Convert.ToDouble(amount, CultureInfo.InvariantCulture);
            return;
        }
        cell.Value = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    private static XLWorkbook OpenTemplate()
    {
        var assembly = typeof(CarQueryLogExcelService).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("未找到嵌入的查询日志 XLSX 模板。");
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("无法读取嵌入的查询日志 XLSX 模板。");
        return new XLWorkbook(stream);
    }
}
