using CarMonit.Domain.Entities;
namespace CarMonit.Domain.Vehicles;

/// <summary>映射管理库 car_fee_record 收费关联记录；不代表原始收费交易事实表。</summary>
public sealed class CarFeeRecord : AuditedEntity
{
    /// <summary>车辆档案主键。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>入口收费站编码。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口日期，JSON 格式为 yyyy-MM-dd。</summary>
    public DateOnly? InTime { get; set; }
    /// <summary>出口收费站编码。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口收费站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口日期，JSON 格式为 yyyy-MM-dd。</summary>
    public DateOnly? OutTime { get; set; }
    /// <summary>交易类型编码；业务数据约定 1 为出口交易、2 为逃费补缴。</summary>
    public string? ChargeType { get; set; }
    /// <summary>收费金额，精度与数据库 decimal(19,2) 对齐。</summary>
    public decimal? Amount { get; set; }
    /// <summary>关联异常流水主键；数据库列为 NOT NULL。</summary>
    public string? ExceptId { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>业务状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>按创建日期过滤的开始日，yyyy-MM-dd。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>按创建日期过滤的结束日，yyyy-MM-dd。</summary>
    public string? ApplyTime2 { get; set; }
}
