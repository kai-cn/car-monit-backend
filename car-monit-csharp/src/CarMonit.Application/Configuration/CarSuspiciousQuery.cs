/*
 * @description 定义可疑车辆 Mapper 完整筛选 DTO 和历史查询入口。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>可疑车辆主档查询条件。</summary>
public sealed class CarSuspiciousQuery
{
    /// <summary>主键。</summary>
    public string? Id { get; set; }
    /// <summary>车牌颜色编码。</summary>
    public string? PlateColor { get; set; }
    /// <summary>车牌号精确查询。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>车辆轴数。</summary>
    public long? CarNum { get; set; }
    /// <summary>通行标识。</summary>
    public string? PassType { get; set; }
    /// <summary>入口收费站 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口通行时间。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口收费站 ID。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口收费站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口通行时间。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>首个门架 ID。</summary>
    public string? GantryStationId { get; set; }
    /// <summary>首个门架名称。</summary>
    public string? GantrytStation { get; set; }
    /// <summary>首个门架时间。</summary>
    public DateTime? GantryTime { get; set; }
    /// <summary>入口图片附件 ID 列表。</summary>
    public string? FileIds { get; set; }
    /// <summary>末端门架 ID。</summary>
    public string? OutGantryStationId { get; set; }
    /// <summary>末端门架名称。</summary>
    public string? OutGantrytStation { get; set; }
    /// <summary>末端门架时间。</summary>
    public DateTime? OutGantryTime { get; set; }
    /// <summary>末端图片附件 ID 列表。</summary>
    public string? OutFileIds { get; set; }
    /// <summary>逃费类型编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>逃费类型名称 contains 查询。</summary>
    public string? EscapedTypeName { get; set; }
    /// <summary>异常门架次数。</summary>
    public long? EscapedNum { get; set; }
    /// <summary>是否确认逃费。</summary>
    public string? IsExcept { get; set; }
    /// <summary>可疑原因。</summary>
    public string? ExceptRemark { get; set; }
    /// <summary>可疑附件。</summary>
    public string? ExceptFileIds { get; set; }
    /// <summary>核实状态。</summary>
    public string? CheckStatus { get; set; }
    /// <summary>机构 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>机构名称 contains 查询。</summary>
    public string? OrgName { get; set; }
    /// <summary>白名单状态。</summary>
    public string? IsWhite { get; set; }
    /// <summary>白名单原因。</summary>
    public string? WhiteRemark { get; set; }
    /// <summary>白名单附件。</summary>
    public string? WhiteFileIds { get; set; }
    /// <summary>路线编码。</summary>
    public string? RoadCode { get; set; }
    /// <summary>路线名称 contains 查询。</summary>
    public string? RoadName { get; set; }
    /// <summary>路段编码；Mapper 在 track_names 中执行 contains。</summary>
    public string? SectionCode { get; set; }
    /// <summary>路段名称；Mapper 在 track_names 中执行 contains。</summary>
    public string? SectionName { get; set; }
    /// <summary>轨迹 ID。</summary>
    public string? TrackId { get; set; }
    /// <summary>轨迹 JSON 精确筛选（通常不建议提供）。</summary>
    public string? TrackJosn { get; set; }
    /// <summary>设备/路段编码范围，track_names contains。</summary>
    public string? TrackNames { get; set; }
    /// <summary>场景备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>所属单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建人 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>车牌号 contains 查询。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>选择对象/范围编码，Controller 会映射到 TrackNames。</summary>
    public string? Code { get; set; }
    /// <summary>入口通行开始时间。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>入口通行结束时间。</summary>
    public string? ApplyTime2 { get; set; }
}
