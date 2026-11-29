/*
 * @description 定义 CarExceptRecordMapper 查询参数，与实际表字段保持对应。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>异常追缴记录筛选条件。</summary>
public sealed class CarExceptRecordQuery
{
    /// <summary>Id 筛选条件。</summary>
    public string? Id { get; set; }
    /// <summary>CarId 筛选条件。</summary>
    public string? CarId { get; set; }
    /// <summary>CarNo 筛选条件。</summary>
    public string? CarNo { get; set; }
    /// <summary>CarType 筛选条件。</summary>
    public string? CarType { get; set; }
    /// <summary>CarVehicle 筛选条件。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>CarNum 筛选条件。</summary>
    public int? CarNum { get; set; }
    /// <summary>PassType 筛选条件。</summary>
    public string? PassType { get; set; }
    /// <summary>InStationId 筛选条件。</summary>
    public string? InStationId { get; set; }
    /// <summary>InStation 筛选条件。</summary>
    public string? InStation { get; set; }
    /// <summary>InTime 筛选条件。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>OutStationId 筛选条件。</summary>
    public string? OutStationId { get; set; }
    /// <summary>OutStation 筛选条件。</summary>
    public string? OutStation { get; set; }
    /// <summary>OutTime 筛选条件。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>TotalAmount 筛选条件。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>ChargeAmount 筛选条件。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>DifAmount 筛选条件。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>EscapedType 筛选条件。</summary>
    public string? EscapedType { get; set; }
    /// <summary>ConfirmId 筛选条件。</summary>
    public string? ConfirmId { get; set; }
    /// <summary>Remark 筛选条件。</summary>
    public string? Remark { get; set; }
    /// <summary>BackCol1 筛选条件。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>BackCol2 筛选条件。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>Status 筛选条件。</summary>
    public string? Status { get; set; }
    /// <summary>Sort 筛选条件。</summary>
    public int? Sort { get; set; }
    /// <summary>EpsId 筛选条件。</summary>
    public long? EpsId { get; set; }
    /// <summary>CreateBy 筛选条件。</summary>
    public long? CreateBy { get; set; }
    /// <summary>CreateTime 筛选条件。</summary>
    public DateTime? CreateTime { get; set; }
    /// <summary>UpdateBy 筛选条件。</summary>
    public long? UpdateBy { get; set; }
    /// <summary>UpdateTime 筛选条件。</summary>
    public DateTime? UpdateTime { get; set; }
    /// <summary>TenantId 筛选条件。</summary>
    public long? TenantId { get; set; }
    /// <summary>applyTime1 筛选条件。</summary>
    public string? applyTime1 { get; set; }
    /// <summary>applyTime2 筛选条件。</summary>
    public string? applyTime2 { get; set; }
    /// <summary>applyTime3 筛选条件。</summary>
    public string? applyTime3 { get; set; }
    /// <summary>applyTime4 筛选条件。</summary>
    public string? applyTime4 { get; set; }
    /// <summary>carNoQuery 筛选条件。</summary>
    public string? carNoQuery { get; set; }
    /// <summary>逗号分隔的异常流水 ID 集合，用于补缴单详情读取。</summary>
    public string? ExceptIds { get; set; }
    /// <summary>item 筛选条件。</summary>
    public string? item { get; set; }
    /// <summary>fkId 筛选条件。</summary>
    public string? fkId { get; set; }
    /// <summary>管理中心 ID，对应异常流水 eps_id。</summary>
    public long? OrgId { get; set; }
}
