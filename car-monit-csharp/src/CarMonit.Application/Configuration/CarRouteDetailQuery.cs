namespace CarMonit.Application.Configuration;

/// <summary>与 Java CarRouteDetailMapper.xml 筛选条件一致的常用路线明细查询。</summary>
public sealed class CarRouteDetailQuery
{
    /// <summary>路线明细主键。</summary>
    public string? Id { get; set; }
    /// <summary>所属路线主键。</summary>
    public string? RouteId { get; set; }
    /// <summary>车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>数据来源编码。</summary>
    public string? DataSource { get; set; }
    /// <summary>数据来源名称包含匹配。</summary>
    public string? DataSourceName { get; set; }
    /// <summary>最后通行日期精确匹配。</summary>
    public DateOnly? LastPassTime { get; set; }
    /// <summary>最后通行图片精确匹配。</summary>
    public string? LastPassPicture { get; set; }
    /// <summary>最后通行类型编码。</summary>
    public string? LastPassType { get; set; }
    /// <summary>最后通行地址。</summary>
    public string? LastPassAddress { get; set; }
    /// <summary>最后通行经度文本。</summary>
    public string? LastPassLongitude { get; set; }
    /// <summary>最后通行纬度文本。</summary>
    public string? LastPassLatitude { get; set; }
    /// <summary>最后通行方向编码。</summary>
    public string? LastPassCardirection { get; set; }
    /// <summary>最后通行管理中心路段 ID。</summary>
    public string? RoadSectionId { get; set; }
    /// <summary>最后通行管理中心路段名称包含匹配。</summary>
    public string? RoadSectionName { get; set; }
    /// <summary>预计下一通行日期精确匹配。</summary>
    public DateOnly? NextPassTime { get; set; }
    /// <summary>预计下一通行类型编码。</summary>
    public string? NextPassType { get; set; }
    /// <summary>预计下一通行地址。</summary>
    public string? NextPassAddress { get; set; }
    /// <summary>预计下一通行经度文本。</summary>
    public string? NextPassLongitude { get; set; }
    /// <summary>预计下一通行纬度文本。</summary>
    public string? NextPassLatitude { get; set; }
    /// <summary>管理中心 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>管理中心名称包含匹配。</summary>
    public string? OrgName { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>业务状态编码。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>创建单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户 ID。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间开始日（包含）。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间结束日（包含整日）。</summary>
    public string? ApplyTime2 { get; set; }
}
