/*
 * @description 定义与 Java CarSplitRecordMapper.xml 筛选字段逐一对应的查询条件。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Vehicles;

namespace CarMonit.Application.Configuration;

/// <summary>拆分流水管理记录查询条件。</summary>
public sealed class CarSplitRecordQuery
{
    /// <summary>记录 ID。</summary>
    public string? Id { get; set; }
    /// <summary>车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>通信标识。</summary>
    public string? PassType { get; set; }
    /// <summary>入口收费站 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口时间精确匹配。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口收费站 ID。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口收费站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口时间精确匹配。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>拆分金额精确匹配。</summary>
    public decimal? Amount { get; set; }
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
    /// <summary>创建时间范围开始日，包含。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间范围结束日，包含整日。</summary>
    public string? ApplyTime2 { get; set; }
}
