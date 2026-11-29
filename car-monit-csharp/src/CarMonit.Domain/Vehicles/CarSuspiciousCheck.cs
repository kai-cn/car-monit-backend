/*
 * @description 映射管理库 car_suspicious_check 人工核实明细及收费金额核算行。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>可疑车辆人工核实的逃费类型与金额明细。</summary>
public sealed class CarSuspiciousCheck : AuditedEntity
{
    /// <summary>关联可疑车辆主档 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>核实后是否确认可疑。</summary>
    public string? SuspicousFlag { get; set; }
    /// <summary>逃费类型字典编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>实际收费金额。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>应收金额。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>两者差额。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>人工核实附件内容/ID 列表。</summary>
    public string? Attachments { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>记录状态。</summary>
    public string? Status { get; set; }
    /// <summary>创建时间范围开始日。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间范围结束日。</summary>
    public string? ApplyTime2 { get; set; }
}
