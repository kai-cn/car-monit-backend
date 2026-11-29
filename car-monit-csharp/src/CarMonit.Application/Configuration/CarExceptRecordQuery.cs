namespace CarMonit.Application.Configuration;

/// <summary>与 Java CarExceptRecordMapper.xml 对齐的异常流水筛选项。</summary>
public sealed class CarExceptRecordQuery
{
    /// <summary>异常流水主键精确筛选。</summary>
    public string? Id { get; set; }
    /// <summary>车辆档案 ID 精确筛选。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码精确筛选。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型精确筛选。</summary>
    public string? CarType { get; set; }
    /// <summary>车种精确筛选。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>轴数精确筛选。</summary>
    public int? CarNum { get; set; }
    /// <summary>通行标识精确筛选。</summary>
    public string? PassType { get; set; }
    /// <summary>入口站编码精确筛选。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口站名称包含匹配。</summary>
    public string? InStation { get; set; }
    /// <summary>入口时间精确筛选。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口站编码精确筛选。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口站名称包含匹配。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口时间精确筛选。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>应缴金额精确筛选。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>收费金额精确筛选。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>差额精确筛选。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>逃费类型编码精确筛选。</summary>
    public string? EscapedType { get; set; }
    /// <summary>备用字段一精确筛选。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二精确筛选。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>补缴状态精确筛选。</summary>
    public string? Status { get; set; }
    /// <summary>业务排序值筛选。</summary>
    public int? Sort { get; set; }
    /// <summary>录入单位 ID 筛选。</summary>
    public long? EpsId { get; set; }
    /// <summary>单位列表模式的录入单位 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>租户 ID 筛选。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户 ID 筛选。</summary>
    public long? CreateBy { get; set; }
    /// <summary>入口时间范围开始值（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>出口时间范围结束值（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>出口时间范围开始值（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime3 { get; set; }
    /// <summary>出口时间范围结束值（yyyy-MM-dd HH:mm:ss）。</summary>
    public string? ApplyTime4 { get; set; }
    /// <summary>按车牌号包含匹配。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>按逗号分隔的异常流水 ID 集合匹配。</summary>
    public string? ExceptIds { get; set; }
}
