/*
 * @description 定义 car_track_info 管理列表和历史轨迹 API 的筛选 DTO。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>轨迹管理记录查询条件。</summary>
public sealed class CarTrackInfoQuery
{
    /// <summary>主键。</summary>
    public string? Id { get; set; }
    /// <summary>车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号。</summary>
    public string? CarNo { get; set; }
    /// <summary>经度文本。</summary>
    public string? Longitude { get; set; }
    /// <summary>纬度文本。</summary>
    public string? Latitude { get; set; }
    /// <summary>设备类型。</summary>
    public string? DeviceType { get; set; }
    /// <summary>设备编号。</summary>
    public string? DeviceNo { get; set; }
    /// <summary>车道编号。</summary>
    public string? LaneNo { get; set; }
    /// <summary>抓拍时间精确匹配。</summary>
    public DateTime? SnapTime { get; set; }
    /// <summary>接收时间精确匹配。</summary>
    public DateTime? ReceiveTime { get; set; }
    /// <summary>图片资源地址。</summary>
    public string? SnapPic { get; set; }
    /// <summary>路段 ID。</summary>
    public string? RoadSectionId { get; set; }
    /// <summary>路段名称；执行 contains 模糊查询。</summary>
    public string? RoadSectionName { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>创建单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间范围开始值，精确到秒。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间范围结束值，精确到秒且包含。</summary>
    public string? ApplyTime2 { get; set; }
}

/// <summary>按车牌调用 car-monit-api 检索历史轨迹的条件。</summary>
public sealed record CarTrackHistoryQuery
{
    /// <summary>车牌号；API 使用 envehicleid 查询。</summary>
    public string? CarNo { get; init; }
    /// <summary>时间范围开始值。</summary>
    public string? ApplyTime1 { get; init; }
    /// <summary>时间范围结束值。</summary>
    public string? ApplyTime2 { get; init; }
}
