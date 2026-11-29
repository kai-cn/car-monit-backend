/*
 * @description 使用 ClosedXML 生成确认补缴、待关注车辆、PC 统计及堵漏增收 XLSX。
 * @author GPT-6
 * @date 2026-11-29
 * @dependencies ClosedXML
 */
using System.Globalization;
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Replenishments;
using ClosedXML.Excel;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>补缴业务的 XLSX 导出实现。</summary>
/// <param name="confirmService">确认补缴及待关注车辆分页服务。</param>
/// <param name="aduitService">补缴处理明细分页服务。</param>
/// <param name="statisticsService">PC 统计和收入明细查询服务。</param>
/// <param name="dictDataService">读取车型、车种及逃费类型字典。</param>
/// <remarks>原 Java EasyPOI 模板文件尚未随 C# 迁移仓库提供；本服务生成同列含义的 XLSX 工作簿，不伪称字节级模板一致。</remarks>
public sealed class ReplenishmentExcelService(
    ICarConfimFreeService confirmService,
    ICarAduitFreeService aduitService,
    IReplenishmentStatisticsService statisticsService,
    ISysDictDataService dictDataService) : IReplenishmentExcelService
{
    private const int PageSize=200;
    private const int MaxRows=10_000;
    private const string ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <inheritdoc/>
    public async Task<ReplenishmentExcelFile> ExportConfirmListAsync(
        CarConfimFree query,bool concerned,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows=await ReadPagesAsync(
            (page,size)=>concerned
                ?confirmService.QueryConcernedPageAsync(query,page,size,cancellationToken)
                :confirmService.QueryPageAsync(query,page,size,cancellationToken),
            cancellationToken).ConfigureAwait(false);
        var carTypes=await ReadDictionaryAsync("car_type",cancellationToken).ConfigureAwait(false);
        var carVehicles=await ReadDictionaryAsync("car_vehicle",cancellationToken).ConfigureAwait(false);
        var escapedTypes=await ReadDictionaryAsync("escaped_type",cancellationToken).ConfigureAwait(false);
        var headers=concerned
            ?new[]{"车牌号","车型","车种","逃费类型","异常数量","异常金额（元）","应缴金额（元）","已收金额（元）","待补缴金额（元）","单位名称","联系人员","联系电话","备注"}
            :new[]{"车牌号","车型","车种","录入单位","录入人员","录入金额（元）","处理金额（元）","异常流水 ID","逃费类型","状态","创建时间","备注"};
        using var workbook=CreateWorkbook(concerned?"待关注车辆":"确认补缴",headers,out var sheet);
        for(var index=0;index<rows.Count;index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item=rows[index];
            var values=concerned
                ?new object?[]{item.CarNo,Translate(carTypes,item.CarType),Translate(carVehicles,item.CarVehicle),TranslateMulti(escapedTypes,item.EscapedTypes),item.ConfimFreeNum,item.DifAmount,item.TotalAmount,item.ChargeAmount,item.DifAmount,item.OrgName,item.LinkName,item.LinkPhone,item.Remark}
                :new object?[]{item.CarNo,Translate(carTypes,item.CarType),Translate(carVehicles,item.CarVehicle),item.OrgName,item.UserNames,item.Amount,item.AduitAmount,item.ExceptIds,TranslateMulti(escapedTypes,item.EscapedTypes),item.Status,item.CreateTime,item.Remark};
            WriteRow(sheet,index+2,values);
        }
        return Save(workbook,concerned?"待关注车辆":"确认补缴");
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentExcelFile> ExportAduitListAsync(CarAduitFreeQuery query,CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows=await ReadPagesAsync((page,size)=>aduitService.QueryPageAsync(query,page,size,cancellationToken),cancellationToken).ConfigureAwait(false);
        var carTypes=await ReadDictionaryAsync("car_type",cancellationToken).ConfigureAwait(false);
        var carVehicles=await ReadDictionaryAsync("car_vehicle",cancellationToken).ConfigureAwait(false);
        using var workbook=CreateWorkbook("补缴处理",["车牌号","车型","车种","确认单 ID","处理单位","处理人员","处理金额（元）","状态","创建时间","备注"],out var sheet);
        for(var index=0;index<rows.Count;index++)
        {
            var item=rows[index];
            WriteRow(sheet,index+2,[item.CarNo,Translate(carTypes,item.CarType),Translate(carVehicles,item.CarVehicle),item.ConfirmId,item.OrgName,item.UserNames,item.Amount,item.Status,item.CreateTime,item.Remark]);
        }
        return Save(workbook,"补缴处理");
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentExcelFile> ExportPcCarStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var rows=await statisticsService.GetPcCarStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        EnsureExportLimit(rows.Count);
        using var workbook=CreateWorkbook("逃费分类统计",
            ["管理中心 ID","管理中心名称","少轴数量","少轴金额（元）","屏蔽数量","屏蔽金额（元）","货车客标数量","货车客标金额（元）","有入无出数量","有入无出金额（元）","绿通换挂数量","绿通换挂金额（元）","其他数量","其他金额（元）","合计车辆数","合计金额（元）"],out var sheet);
        for(var i=0;i<rows.Count;i++)
        {
            var x=rows[i];
            WriteRow(sheet,i+2,[x.OrgId,x.OrgName,x.EscapedType10Num,x.EscapedType10Amount,x.EscapedType20Num,x.EscapedType20Amount,x.EscapedType30Num,x.EscapedType30Amount,x.EscapedType40Num,x.EscapedType40Amount,x.EscapedType50Num,x.EscapedType50Amount,x.EscapedType60Num,x.EscapedType60Amount,x.TotalNum,x.TotalAmount]);
        }
        return Save(workbook,"逃费分类统计");
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentExcelFile> ExportIncomeStatisticsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var rows=await statisticsService.GetPcIncomeStatisticsAsync(query,cancellationToken).ConfigureAwait(false);
        EnsureExportLimit(rows.Count);
        using var workbook=CreateWorkbook("堵漏增收统计",["单位 ID","单位名称","堵漏增收金额（元）","涉及车牌数"],out var sheet);
        for(var i=0;i<rows.Count;i++)
        {
            var x=rows[i];
            WriteRow(sheet,i+2,[x.OrgId,x.OrgName,x.Amount,x.CarNum]);
        }
        return Save(workbook,"堵漏增收统计");
    }

    /// <inheritdoc/>
    public async Task<ReplenishmentExcelFile> ExportIncomeDetailsAsync(ReplenishmentStatisticsQuery query,CancellationToken cancellationToken=default)
    {
        var first=await statisticsService.GetIncomeDetailsAsync(query,1,PageSize,cancellationToken).ConfigureAwait(false);
        if(first.Total>MaxRows)throw new ArgumentOutOfRangeException(nameof(query),$"当前筛选命中 {first.Total} 条收入明细；单次导出最多支持 {MaxRows} 条，请缩小查询范围。");
        var rows=new List<ReplenishmentIncomeDetail>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages=(int)Math.Ceiling(first.Total/(double)PageSize);
        for(var page=2;page<=pages;page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next=await statisticsService.GetIncomeDetailsAsync(query,page,PageSize,cancellationToken).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }
        using var workbook=CreateWorkbook("堵漏增收明细",["车牌号","录入单位 ID","录入单位","金额（元）","创建时间"],out var sheet);
        for(var i=0;i<rows.Count;i++)
        {
            var x=rows[i];
            WriteRow(sheet,i+2,[x.CarNo,x.OrgId,x.OrgName,x.Amount,x.CreateTime]);
        }
        return Save(workbook,"堵漏增收明细");
    }

    private static async Task<List<T>> ReadPagesAsync<T>(
        Func<int,int,Task<(IReadOnlyList<T> Rows,long Total)>> load,CancellationToken cancellationToken)
    {
        var first=await load(1,PageSize).ConfigureAwait(false);
        if(first.Total>MaxRows)throw new ArgumentOutOfRangeException(nameof(load),$"当前筛选命中 {first.Total} 条记录；单次导出最多支持 {MaxRows} 条，请缩小查询范围。");
        var rows=new List<T>((int)first.Total);
        rows.AddRange(first.Rows);
        var pages=(int)Math.Ceiling(first.Total/(double)PageSize);
        for(var page=2;page<=pages;page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next=await load(page,PageSize).ConfigureAwait(false);
            rows.AddRange(next.Rows);
        }
        return rows;
    }

    private async Task<Dictionary<string,string>> ReadDictionaryAsync(string type,CancellationToken cancellationToken)
    {
        var rows=await dictDataService.FindByTypeAsync(type,cancellationToken).ConfigureAwait(false);
        return rows.GroupBy(x=>x.DictValue,StringComparer.Ordinal).ToDictionary(x=>x.Key,x=>x.First().DictLabel,StringComparer.Ordinal);
    }

    private static string Translate(IReadOnlyDictionary<string,string> map,string? value)=>
        string.IsNullOrWhiteSpace(value)?"":map.GetValueOrDefault(value,value);

    private static string TranslateMulti(IReadOnlyDictionary<string,string> map,string? values)
    {
        if(string.IsNullOrWhiteSpace(values))return "";
        return string.Join(",",values.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
            .Select(value=>Translate(map,value)));
    }

    private static XLWorkbook CreateWorkbook(string sheetName,IReadOnlyList<string> headers,out IXLWorksheet sheet)
    {
        var workbook=new XLWorkbook();
        sheet=workbook.Worksheets.Add(sheetName);
        for(var i=0;i<headers.Count;i++)
        {
            sheet.Cell(1,i+1).Value=headers[i];
            sheet.Cell(1,i+1).Style.Font.Bold=true;
        }
        sheet.SheetView.FreezeRows(1);
        return workbook;
    }

    private static void WriteRow(IXLWorksheet sheet,int row,IReadOnlyList<object?> values)
    {
        for(var column=0;column<values.Count;column++)WriteCell(sheet.Cell(row,column+1),values[column]);
    }

    private static void WriteCell(IXLCell cell,object? value)
    {
        switch(value)
        {
            case null: cell.Clear(XLClearOptions.Contents); break;
            case DateTime date: cell.Value=date; cell.Style.DateFormat.Format="yyyy-mm-dd hh:mm:ss"; break;
            case DateTimeOffset date: cell.Value=date.LocalDateTime; cell.Style.DateFormat.Format="yyyy-mm-dd hh:mm:ss"; break;
            case decimal number: cell.Value=Convert.ToDouble(number,CultureInfo.InvariantCulture); cell.Style.NumberFormat.Format="#,##0.00"; break;
            case int number: cell.Value=number; break;
            case long number: cell.Value=number; break;
            case double number: cell.Value=number; break;
            case bool boolean: cell.Value=boolean; break;
            default: cell.Value=Convert.ToString(value,CultureInfo.InvariantCulture)??""; break;
        }
    }

    private static ReplenishmentExcelFile Save(XLWorkbook workbook,string prefix)
    {
        var stream=new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position=0;
        var timestamp=DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss",CultureInfo.InvariantCulture);
        return new ReplenishmentExcelFile(stream,$"{prefix}_{timestamp}.xlsx");
    }

    private static void EnsureExportLimit(int count)
    {
        if(count>MaxRows)throw new ArgumentOutOfRangeException(nameof(count),$"当前统计有 {count} 行，超过单次导出上限 {MaxRows}。");
    }
}