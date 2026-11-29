/*
 * @description 定义与 Java CarRouteInfoMapper.xml 完全对应的常用路线筛选条件。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>常用路线主档查询条件。</summary>
public sealed class CarRouteInfoQuery
{
    /// <summary>主键。</summary>
    public string? Id { get; set; }
    /// <summary>关联车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号，精确匹配。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型字典编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种字典编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>车辆轴数。</summary>
    public long? CarNum { get; set; }
    /// <summary>起点通行地址。</summary>
    public string? StartAddress { get; set; }
    /// <summary>起点经度文本。</summary>
    public string? StartLongitude { get; set; }
    /// <summary>起点纬度文本。</summary>
    public string? StartLatitude { get; set; }
    /// <summary>终点通行地址。</summary>
    public string? EndAddress { get; set; }
    /// <summary>终点经度文本。</summary>
    public string? EndLongitude { get; set; }
    /// <summary>终点纬度文本。</summary>
    public string? EndLatitude { get; set; }
    /// <summary>路线 JSON 快照，按 Java Mapper 精确匹配。</summary>
    public string? RouteDetail { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>业务状态。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>创建单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间开始日，包含。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间结束日，包含整日。</summary>
    public string? ApplyTime2 { get; set; }
}
