/*
 * @description 映射管理库 car_route_info 常用路线主档，与亿级轨迹事实表分离。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>常用路线主档；route_detail 保存路线几何/设备节点 JSON 快照。</summary>
/// <remarks>该实体不代表 zdata_trail_tracks 事实轨迹表，也不承载实时车辆流水。</remarks>
public sealed class CarRouteInfo : AuditedEntity
{
    /// <summary>关联车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号。</summary>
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
    /// <summary>路线 JSON 快照。</summary>
    /// <value>保留原 Java route_detail 文本，不对设备节点格式作未经证实的转换。</value>
    public string? RouteDetail { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>业务状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>创建时间筛选开始日，yyyy-MM-dd。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间筛选结束日，包含整日。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>导出展示用创建时间字符串。</summary>
    public string? CreateTimeStr { get; set; }
}
