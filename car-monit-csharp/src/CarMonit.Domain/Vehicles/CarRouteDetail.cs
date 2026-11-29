using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>映射管理库 car_route_detail 常用路线最后/下一通行快照。</summary>
/// <remarks>此记录用于路线详情展示，不存储道路轨迹几何或每个设备的实时通行明细。</remarks>
public sealed class CarRouteDetail : AuditedEntity
{
    /// <summary>所属常用路线主键。</summary>
    public string? RouteId { get; set; }
    /// <summary>车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>数据来源编码。</summary>
    public string? DataSource { get; set; }
    /// <summary>数据来源显示名称。</summary>
    public string? DataSourceName { get; set; }
    /// <summary>最近一次通行日期；JSON 兼容格式 yyyy-MM-dd。</summary>
    public DateOnly? LastPassTime { get; set; }
    /// <summary>最近一次通行图片地址或附件引用。</summary>
    public string? LastPassPicture { get; set; }
    /// <summary>最近一次通行类型编码。</summary>
    public string? LastPassType { get; set; }
    /// <summary>最近一次通行地址。</summary>
    public string? LastPassAddress { get; set; }
    /// <summary>最近一次通行经度文本。</summary>
    public string? LastPassLongitude { get; set; }
    /// <summary>最近一次通行纬度文本。</summary>
    public string? LastPassLatitude { get; set; }
    /// <summary>最近一次车辆行驶方向编码。</summary>
    public string? LastPassCardirection { get; set; }
    /// <summary>最近一次通行对应的管理中心路段 ID。</summary>
    public string? RoadSectionId { get; set; }
    /// <summary>最近一次通行对应的管理中心路段名称。</summary>
    public string? RoadSectionName { get; set; }
    /// <summary>预计下一次通行日期；JSON 兼容格式 yyyy-MM-dd。</summary>
    public DateOnly? NextPassTime { get; set; }
    /// <summary>预计下一次通行类型编码。</summary>
    public string? NextPassType { get; set; }
    /// <summary>预计下一次通行地址。</summary>
    public string? NextPassAddress { get; set; }
    /// <summary>预计下一次通行经度文本。</summary>
    public string? NextPassLongitude { get; set; }
    /// <summary>预计下一次通行纬度文本。</summary>
    public string? NextPassLatitude { get; set; }
    /// <summary>所属管理中心 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>所属管理中心名称。</summary>
    public string? OrgName { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>业务状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>创建时间筛选开始日，yyyy-MM-dd。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间筛选结束日，yyyy-MM-dd。</summary>
    public string? ApplyTime2 { get; set; }
}
