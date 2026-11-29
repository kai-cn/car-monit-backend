using CarMonit.Domain.Warnings;

namespace CarMonit.Application.Configuration;

/// <summary>预警车辆 Mapper 查询对象。</summary>
public sealed class CarWarningInfoQuery
{
    /// <summary>主键精确筛选。</summary>
    public string? Id { get; set; }
    /// <summary>关联车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号包含匹配。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>轴数。</summary>
    public int? CarNum { get; set; }
    /// <summary>入口站 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口时间。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>门架设备编码。</summary>
    public string? GantryStationId { get; set; }
    /// <summary>门架名称包含匹配。</summary>
    public string? GantrytStation { get; set; }
    /// <summary>门架抓拍时间。</summary>
    public DateTime? GantryTime { get; set; }
    /// <summary>附件 ID 字符串。</summary>
    public string? FileIds { get; set; }
    /// <summary>预计下一通行点时间。</summary>
    public DateTime? NextPassTime { get; set; }
    /// <summary>预计下一通行点类型。</summary>
    public string? NextPassType { get; set; }
    /// <summary>预计下一通行点地址。</summary>
    public string? NextPassAddress { get; set; }
    /// <summary>预计下一通行点经度。</summary>
    public string? NextPassLongitude { get; set; }
    /// <summary>预计下一通行点纬度。</summary>
    public string? NextPassLatitude { get; set; }
    /// <summary>路线编码，匹配 track_names 内容。</summary>
    public string? RoadCode { get; set; }
    /// <summary>路线名称包含匹配。</summary>
    public string? RoadName { get; set; }
    /// <summary>路段编码，匹配 track_names 内容。</summary>
    public string? SectionCode { get; set; }
    /// <summary>路段名称包含匹配。</summary>
    public string? SectionName { get; set; }
    /// <summary>关联轨迹 ID。</summary>
    public string? TrackId { get; set; }
    /// <summary>轨迹 JSON 精确匹配（只允许详情数据维护用途）。</summary>
    public string? TrackJosn { get; set; }
    /// <summary>轨迹名称/设备信息包含匹配。</summary>
    public string? TrackNames { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态编码。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>所属单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>入口时间范围开始（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>入口时间范围结束（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>车牌号部分查询。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>当前在线/历史查询标志：curDate/histhory。</summary>
    public string? Flag { get; set; }
    /// <summary>当前日期 yyyyMMdd。</summary>
    public string? FlagTime { get; set; }
    /// <summary>兼容 Java 前端历史拼写 queryRante；为空时列表默认为当天在线预警。</summary>
    public string? QueryRante { get; set; }
    /// <summary>设施编码多值输入；Controller 解析后转换为 CodeList。</summary>
    public string? Code { get; set; }
    /// <summary>抓拍设施类型：1 收费站、2 门架、3 服务区。</summary>
    public string? Type { get; set; }
    /// <summary>逃费类型包含匹配（car_info.escaped_type）。</summary>
    public string? EscapedType { get; set; }
    /// <summary>车牌颜色编码（car_info.plate_color）。</summary>
    public string? PlateColor { get; set; }
    /// <summary>路段编码多值列表；任一值出现在 track_names 中即可。</summary>
    public IReadOnlyList<string> SectionCodeList { get; set; } = [];
    /// <summary>设施编码或抓拍类型多值列表；任一值出现在 track_names 中即可。</summary>
    public IReadOnlyList<string> CodeList { get; set; } = [];
}

/// <summary>实时预警列表查询参数，对应 Java CarLocationParam 的可见字段。</summary>
public sealed class CarWarningLiveQuery
{
    /// <summary>路线编码。</summary>
    public string? RoadCode { get; set; }
    /// <summary>路段编码。</summary>
    public string? SectionCode { get; set; }
    /// <summary>管理中心机构编码。</summary>
    public string? OrgCode { get; set; }
    /// <summary>收费站编码。</summary>
    public string? TollCode { get; set; }
    /// <summary>门架编码。</summary>
    public string? GantryCode { get; set; }
    /// <summary>逃费类型编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>服务区编码。</summary>
    public string? Fwqbm { get; set; }
    /// <summary>抓拍类型 1 收费站、2 门架、3 服务区。</summary>
    public string? Type { get; set; }
    /// <summary>前端传递的设施多值编码；逗号结尾允许清理。</summary>
    public string? Code { get; set; }
    /// <summary>车牌号部分匹配。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>当前用户通知方式规则值。</summary>
    public IReadOnlyList<string> NoticeRangeIds { get; set; } = [];
    /// <summary>告警触发分钟阈值，Java 默认 10 分钟。</summary>
    public int TriggerMinutes { get; set; } = 10;
}

/// <summary>实时预警列表缓存读取条件。</summary>
public sealed record CarWarningLiveSnapshotQuery(
    string CurrentDate,
    IReadOnlyList<string> RoadCodes,
    IReadOnlyList<string> SectionCodes,
    IReadOnlyList<string> FacilityCodes,
    string? EscapedType,
    string? CarNoQuery,
    IReadOnlyList<string> NoticeRangeIds,
    int TriggerMinutes);
