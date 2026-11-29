namespace CarMonit.Application.Configuration;

/// <summary>与 Java CarFeeRecordMapper.xml 条件保持一致的收费关联记录筛选项。</summary>
public sealed class CarFeeRecordQuery
{
    /// <summary>记录主键。</summary>
    public string? Id { get; set; }
    /// <summary>车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>入口站编码。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口日期精确匹配。</summary>
    public DateOnly? InTime { get; set; }
    /// <summary>出口站编码。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口日期精确匹配。</summary>
    public DateOnly? OutTime { get; set; }
    /// <summary>交易类型编码。</summary>
    public string? ChargeType { get; set; }
    /// <summary>收费金额精确匹配。</summary>
    public decimal? Amount { get; set; }
    /// <summary>关联异常流水主键。</summary>
    public string? ExceptId { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态编码。</summary>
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
