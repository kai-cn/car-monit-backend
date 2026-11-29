using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>映射 Java car_except_record 异常车辆流水及列表展示字段。</summary>
public sealed class CarExceptRecord : AuditedEntity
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
    /// <summary>通行标识：1 人工，2 ETC。</summary>
    public string? PassType { get; set; }
    /// <summary>入口站编码。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口时间。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口站编码。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口时间。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>应缴金额。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>收费金额。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>差额金额。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>逃费类型字典编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>确认补缴单关联 ID。</summary>
    public string? ConfirmId { get; set; }
    /// <summary>业务备注。</summary>
    public string? Remark { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>补缴状态：0 未补缴、1 部分补缴、2 全部补缴。</summary>
    public string? Status { get; set; }
    /// <summary>创建时间展示值。</summary>
    public string? CreateTimeStr { get; set; }
    /// <summary>入口时间展示值。</summary>
    public string? InTimeStr { get; set; }
    /// <summary>出口时间展示值。</summary>
    public string? OutTimeStr { get; set; }
    /// <summary>录入单位及人员展示值。</summary>
    public string? CreateInfo { get; set; }
    /// <summary>按车牌包含匹配的查询条件。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>开始入口/创建时间筛选值。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>结束出口/创建时间筛选值。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>开始出口时间筛选值。</summary>
    public string? ApplyTime3 { get; set; }
    /// <summary>结束出口时间筛选值。</summary>
    public string? ApplyTime4 { get; set; }
    /// <summary>按逗号分隔的异常流水主键集合筛选。</summary>
    public string? ExceptIds { get; set; }
    /// <summary>单位列表模式的录入单位筛选值。</summary>
    public string? OrgId { get; set; }
    /// <summary>查询车牌对应的异常流水数量。</summary>
    public int? ExceptNum { get; set; }
    /// <summary>查询车牌对应的异常差额汇总。</summary>
    public decimal? ExceptAmount { get; set; }
    /// <summary>查询车牌对应的应缴金额汇总。</summary>
    public decimal? ExceptTotalAmount { get; set; }
    /// <summary>查询车牌对应的收费金额汇总。</summary>
    public decimal? ExceptChargeAmount { get; set; }
}

/// <summary>按车牌汇总的异常流水金额与数量。</summary>
public sealed record CarExceptRecordCount(
    string CarNo, int ExceptNum, decimal ExceptAmount, decimal TotalAmount, decimal ChargeAmount);

/// <summary>异常流水保存结果类别。</summary>
public enum CarExceptRecordSaveStatus
{
    /// <summary>保存成功。</summary>
    Saved,
    /// <summary>同一车牌存在时间重叠的有效异常区间。</summary>
    TimeOverlap,
    /// <summary>待修改的异常流水不存在或已删除。</summary>
    NotFound
}

/// <summary>异常流水删除结果类别。</summary>
public enum CarExceptRecordDeleteStatus
{
    /// <summary>软删除成功。</summary>
    Deleted,
    /// <summary>至少一个异常流水已被有效补缴单引用，拒绝删除。</summary>
    HasReplenishment
}

/// <summary>异常流水保存返回值。</summary>
public sealed record CarExceptRecordSaveResult(CarExceptRecordSaveStatus Status, string? Id);

/// <summary>异常流水删除返回值。</summary>
public sealed record CarExceptRecordDeleteResult(CarExceptRecordDeleteStatus Status, int AffectedRows);
