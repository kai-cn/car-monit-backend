/*
 * @description 映射管理库 car_split_record 拆分流水，与收费事实流水/ES 索引分离。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>人工或 ETC 车辆拆分关联记录。</summary>
/// <remarks>此模型对应管理库 car_split_record，不是 ODS 收费流水，也不触发 GaussDB/ES 查询。</remarks>
public sealed class CarSplitRecord : AuditedEntity
{
    /// <summary>关联车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型字典编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种字典编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>通信标识；Java 字典约定 1 人工、2 ETC。</summary>
    public string? PassType { get; set; }
    /// <summary>入口收费站 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口时间，数据库 datetime。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口收费站 ID。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口收费站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口时间，数据库 datetime。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>拆分金额，精度与数据库 decimal(19,2) 一致。</summary>
    public decimal? Amount { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态；0 正常、1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>创建时间查询开始日，yyyy-MM-dd。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间查询结束日，包含整日。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>导出展示用创建时间文本。</summary>
    public string? CreateTimeStr { get; set; }
}
