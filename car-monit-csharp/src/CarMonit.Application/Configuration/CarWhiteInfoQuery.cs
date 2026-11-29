namespace CarMonit.Application.Configuration;

/// <summary>白名单查询条件，对齐 Java CarWhiteInfoMapper.xml。</summary>
public sealed class CarWhiteInfoQuery
{
    /// <summary>主键精确筛选。</summary>
    public string? Id { get; set; }
    /// <summary>车牌颜色编码精确筛选。</summary>
    public string? PlateColor { get; set; }
    /// <summary>车牌号精确筛选。</summary>
    public string? CarNo { get; set; }
    /// <summary>车牌号部分匹配筛选。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>车型编码精确筛选。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码精确筛选。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>轴数精确筛选。</summary>
    public long? CarNum { get; set; }
    /// <summary>附件 ID 字符串精确筛选。</summary>
    public string? FileIds { get; set; }
    /// <summary>备用字段一精确筛选。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二精确筛选。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>排序字段精确筛选。</summary>
    public int? Sort { get; set; }
    /// <summary>录入单位精确筛选。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户精确筛选。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户精确筛选。</summary>
    public long? CreateBy { get; set; }
}
