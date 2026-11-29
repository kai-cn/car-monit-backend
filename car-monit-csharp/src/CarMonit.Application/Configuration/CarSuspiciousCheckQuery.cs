/*
 * @description 定义与 CarSuspiciousCheckMapper.xml 精确字段及整日创建时间条件对应的查询 DTO。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>人工核实明细筛选条件。</summary>
public sealed class CarSuspiciousCheckQuery
{
    /// <summary>主键。</summary>
    public string? Id { get; set; }
    /// <summary>关联可疑车辆主档 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号。</summary>
    public string? CarNo { get; set; }
    /// <summary>确认可疑标识。</summary>
    public string? SuspicousFlag { get; set; }
    /// <summary>附件字符串。</summary>
    public string? Attachments { get; set; }
    /// <summary>逃费类型编码。</summary>
    public string? EscapedType { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>收费金额。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>应收金额。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>差额。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>状态。</summary>
    public string? Status { get; set; }
    /// <summary>排序值。</summary>
    public int? Sort { get; set; }
    /// <summary>所属单位 ID。</summary>
    public long? EpsId { get; set; }
    /// <summary>租户 ID。</summary>
    public long? TenantId { get; set; }
    /// <summary>创建用户。</summary>
    public long? CreateBy { get; set; }
    /// <summary>创建时间起始日。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间结束日，包含整日。</summary>
    public string? ApplyTime2 { get; set; }
}
