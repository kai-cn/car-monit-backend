/*
 * @description 映射管理库 car_track_info 轨迹管理记录；不包含 zdata_trail_tracks 事实轨迹。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>后台轨迹管理记录和地图展示元信息。</summary>
/// <remarks>高频轨迹主数据通过 car-monit-api 查询；本实体仅对应管理 MySQL 的 car_track_info。</remarks>
public sealed class CarTrackInfo : AuditedEntity
{
    /// <summary>车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>经度文本。</summary>
    public string? Longitude { get; set; }
    /// <summary>纬度文本。</summary>
    public string? Latitude { get; set; }
    /// <summary>用于地图展示的解析后经度。</summary>
    public decimal? LongitudeDec { get; set; }
    /// <summary>用于地图展示的解析后纬度。</summary>
    public decimal? LatitudeDec { get; set; }
    /// <summary>设备类型。</summary>
    public string? DeviceType { get; set; }
    /// <summary>设备编号。</summary>
    public string? DeviceNo { get; set; }
    /// <summary>车道编号。</summary>
    public string? LaneNo { get; set; }
    /// <summary>抓拍时间。</summary>
    public DateTime? SnapTime { get; set; }
    /// <summary>接收时间。</summary>
    public DateTime? ReceiveTime { get; set; }
    /// <summary>抓拍图片路径或资源地址。</summary>
    public string? SnapPic { get; set; }
    /// <summary>管理中心路段 ID。</summary>
    public string? RoadSectionId { get; set; }
    /// <summary>管理中心路段名称。</summary>
    public string? RoadSectionName { get; set; }
    /// <summary>轨迹 ID。</summary>
    public string? TrackId { get; set; }
    /// <summary>轨迹 JSON 快照；仅在详情读取，不进入普通列表。</summary>
    public string? TrackJosn { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态；0 正常、1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>创建时间查询开始值，yyyy-MM-dd HH:mm:ss。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间查询结束值，包含输入时间点。</summary>
    public string? ApplyTime2 { get; set; }
}
