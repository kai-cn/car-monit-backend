/*
 * @description 映射 Java IncomeStatisticParam、CarLocationParam 和 CarLocationVO 的前端查询字段。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>大屏逃费、追缴和收入统计查询参数。</summary>
public sealed class IncomeStatisticParam
{
    /// <summary>管理中心编码；当前部分 API 统计端点不支持机构编码筛选。</summary>
    public string? OrgCode { get; set; }
    /// <summary>统计口径：suo 按所，zhan 按站。</summary>
    public string? QueryDateType { get; set; }
    /// <summary>年份。</summary>
    public string? Year { get; set; }
    /// <summary>月份。</summary>
    public string? Month { get; set; }
    /// <summary>统计开始日期，支持 yyyy-MM-dd 或 yyyy-MM。</summary>
    public string? StartDate { get; set; }
    /// <summary>统计开始时间。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>统计结束时间。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>管理中心 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>逃费类型编码。</summary>
    public string? EscapedType { get; set; }
}

/// <summary>车辆地图点位及实时预警查询参数。</summary>
public sealed class CarLocationParam
{
    /// <summary>管理中心编码。</summary>
    public string? OrgCode { get; set; }
    /// <summary>路线编码，多值逗号分隔。</summary>
    public string? RoadCode { get; set; }
    /// <summary>路段编码，多值逗号分隔。</summary>
    public string? SectionCode { get; set; }
    /// <summary>门架编码，多值逗号分隔。</summary>
    public string? GantryCode { get; set; }
    /// <summary>收费站编码，多值逗号分隔。</summary>
    public string? TollCode { get; set; }
    /// <summary>逃费类型，多值逗号分隔。</summary>
    public string? EscapedType { get; set; }
    /// <summary>服务区编码，多值逗号分隔。</summary>
    public string? Fwqbm { get; set; }
    /// <summary>抓拍设备类别：1 收费站、2 门架、3 服务区。</summary>
    public string? Type { get; set; }
    /// <summary>当前所选设备编码。</summary>
    public string? Code { get; set; }
    /// <summary>车牌部分匹配。</summary>
    public string? CarNoQuery { get; set; }
}

/// <summary>大屏地图上的重点车辆点位。</summary>
public sealed class BigScreenCarLocation
{
    /// <summary>车辆档案主键。</summary>
    public string? Id { get; init; }
    /// <summary>车牌号。</summary>
    public string? CarNo { get; init; }
    /// <summary>车型。</summary>
    public string? CarType { get; init; }
    /// <summary>最后通行经度数值。</summary>
    public decimal? Lon { get; init; }
    /// <summary>最后通行纬度数值。</summary>
    public decimal? Lat { get; init; }
    /// <summary>最后通行经度原值。</summary>
    public string? LonStr { get; init; }
    /// <summary>最后通行纬度原值。</summary>
    public string? LatStr { get; init; }
    /// <summary>车辆状态。</summary>
    public string? Status { get; init; }
    /// <summary>最后通行设备类型。</summary>
    public string? LastPassType { get; init; }
}
