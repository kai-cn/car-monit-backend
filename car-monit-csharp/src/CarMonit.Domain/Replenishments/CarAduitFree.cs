using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Replenishments;

/// <summary>映射 Java car_aduit_free 补缴处理明细。</summary>
public sealed class CarAduitFree : AuditedEntity
{
    /// <summary>所属确认补缴单主键。</summary>
    public string? ConfirmId { get; set; }
    /// <summary>关联车辆 ID；旧 Java 记录可能保存车牌号。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型字典编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种字典编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>处理单位 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>处理单位显示名称。</summary>
    public string? OrgName { get; set; }
    /// <summary>处理人员 ID 集合。</summary>
    public string? UserIds { get; set; }
    /// <summary>处理人员显示名称集合。</summary>
    public string? UserNames { get; set; }
    /// <summary>该笔处理金额。</summary>
    public decimal? Amount { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>处理备注。</summary>
    public string? Remark { get; set; }
    /// <summary>状态：0 正常，1 停用。</summary>
    public string? Status { get; set; }
}

/// <summary>补缴处理明细查询项。</summary>
public sealed class CarAduitFreeQuery
{
    /// <summary>明细主键。</summary>
    public string? Id { get; set; }
    /// <summary>确认单主键。</summary>
    public string? ConfirmId { get; set; }
    /// <summary>车辆 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号包含匹配。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>处理单位 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>处理单位名称包含匹配。</summary>
    public string? OrgName { get; set; }
    /// <summary>处理人员 ID。</summary>
    public string? UserIds { get; set; }
    /// <summary>处理人员名称。</summary>
    public string? UserNames { get; set; }
    /// <summary>处理金额。</summary>
    public decimal? Amount { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建人。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建单位。</summary>
    public long? EpsId { get; set; }
}
