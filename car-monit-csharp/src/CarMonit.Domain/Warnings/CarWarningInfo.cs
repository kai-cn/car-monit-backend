using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Warnings;

/// <summary>映射 Java car_warning_info 预警车辆记录及列表查询扩展字段。</summary>
public sealed class CarWarningInfo : AuditedEntity
{
    /// <summary>关联车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>车辆轴数。</summary>
    public int? CarNum { get; set; }
    /// <summary>入口收费站/门架 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站/门架名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口通行时间。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>当前预警门架设备编码。</summary>
    public string? GantryStationId { get; set; }
    /// <summary>当前预警门架名称；保留数据库列 gantryt_station 的历史拼写。</summary>
    public string? GantrytStation { get; set; }
    /// <summary>当前预警记录的门架抓拍时间。</summary>
    public DateTime? GantryTime { get; set; }
    /// <summary>相关图片附件 ID 列表。</summary>
    public string? FileIds { get; set; }
    /// <summary>预测下一个通行点时间。</summary>
    public DateTime? NextPassTime { get; set; }
    /// <summary>预测下一个通行点类型。</summary>
    public string? NextPassType { get; set; }
    /// <summary>预测下一个通行点地址。</summary>
    public string? NextPassAddress { get; set; }
    /// <summary>预测下一个通行点经度。</summary>
    public string? NextPassLongitude { get; set; }
    /// <summary>预测下一个通行点纬度。</summary>
    public string? NextPassLatitude { get; set; }
    /// <summary>所属路线编码。</summary>
    public string? RoadCode { get; set; }
    /// <summary>所属路线名称。</summary>
    public string? RoadName { get; set; }
    /// <summary>所属路段编码。</summary>
    public string? SectionCode { get; set; }
    /// <summary>所属路段名称。</summary>
    public string? SectionName { get; set; }
    /// <summary>关联原始轨迹 ID。</summary>
    public string? TrackId { get; set; }
    /// <summary>车辆轨迹原文 JSON；大字段仅在详情查询时返回。</summary>
    public string? TrackJosn { get; set; }
    /// <summary>轨迹设备编码集合 JSON/文本，用于旧系统范围匹配。</summary>
    public string? TrackNames { get; set; }
    /// <summary>同步日期标记，Java 查询当天在线/历史记录时使用 yyyyMMdd。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态编码；保留 Java 数据库列的 0/1 字符串值。</summary>
    public string? Status { get; set; }

    /// <summary>导出预警车辆备注；Java 通过公共实体属性提供，当前 car_warning_info DDL 不含此列。</summary>
    public string? Remark { get; set; }
    /// <summary>逃费信息，从 car_info 关联读取。</summary>
    public string? EscapedType { get; set; }
    /// <summary>逃费金额，从 car_info 关联读取。</summary>
    public decimal? EscapedAmount { get; set; }
    /// <summary>车牌颜色字典编码，从 car_info 关联读取。</summary>
    public string? PlateColor { get; set; }
    /// <summary>是否需要对当前用户触发声音/通知告警；0 不需要，1 需要。</summary>
    public string NeedToWarnStr { get; set; } = "0";
    /// <summary>轨迹服务区/收费站设备去重后的附加列表。</summary>
    public IReadOnlyList<CarWarningTrailPoint> TrailFwqList { get; set; } = [];
    /// <summary>入口时间展示值。</summary>
    public string? InTimeStr { get; set; }
    /// <summary>门架时间展示值。</summary>
    public string? GantryTimeStr { get; set; }
    /// <summary>下一个通行时间展示值。</summary>
    public string? NextPassTimeStr { get; set; }
    /// <summary>创建时间展示值。</summary>
    public string? CreateTimeStr { get; set; }

    /// <summary>列表查询：车牌部分匹配。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>列表查询：创建/入口时间范围开始值。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>列表查询：创建/入口时间范围结束值。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>列表查询：当前日期或历史日期；支持 curDate/histhory。</summary>
    public string? Flag { get; set; }
    /// <summary>列表查询：当前日期 yyyyMMdd。</summary>
    public string? FlagTime { get; set; }
    /// <summary>列表查询：兼容旧字段 QueryRante（前端历史拼写）。</summary>
    public string? QueryRante { get; set; }
    /// <summary>列表查询：逃费类型范围。</summary>
    public string? EscapedTypeQuery { get; set; }
    /// <summary>列表查询：车牌颜色字典编码范围。</summary>
    public string? PlateColorQuery { get; set; }
    /// <summary>列表查询：多路段编码匹配轨迹名称。</summary>
    public IReadOnlyList<string> SectionCodeList { get; set; } = [];
    /// <summary>列表查询：收费站/门架/服务区多编码匹配轨迹名称。</summary>
    public IReadOnlyList<string> CodeList { get; set; } = [];
    /// <summary>列表查询：原始设施编码输入。</summary>
    public string? Code { get; set; }
    /// <summary>列表查询：抓拍设施类型 1 收费站、2 门架、3 服务区。</summary>
    public string? Type { get; set; }
}

/// <summary>从实时车辆轨迹缓存抽取的去重服务区/收费站设备信息。</summary>
public sealed class CarWarningTrailPoint
{
    /// <summary>设备编码。</summary>
    public string? DevCode { get; init; }
    /// <summary>设备名称。</summary>
    public string? DevName { get; init; }
    /// <summary>点位来源类型，如 ServiceAreaCapture/StationCapture。</summary>
    public string? StateType { get; init; }
    /// <summary>轨迹点经度。</summary>
    public decimal? Lon { get; init; }
    /// <summary>轨迹点纬度。</summary>
    public decimal? Lat { get; init; }
}
