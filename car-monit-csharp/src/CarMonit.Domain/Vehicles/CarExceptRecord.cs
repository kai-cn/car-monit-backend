/*
 * @description 映射 car_except_record 追缴异常记录表及其管理端数据字段。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>可疑车辆人工核实生成的异常追缴记录。</summary>
public sealed class CarExceptRecord : AuditedEntity
{
    /// <summary>car_id (varchar) 字段。</summary>
    public string? CarId { get; set; }
    /// <summary>car_no (varchar) 字段。</summary>
    public string? CarNo { get; set; }
    /// <summary>car_type (varchar) 字段。</summary>
    public string? CarType { get; set; }
    /// <summary>car_vehicle (varchar) 字段。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>car_num (int) 字段。</summary>
    public int? CarNum { get; set; }
    /// <summary>pass_type (varchar) 字段。</summary>
    public string? PassType { get; set; }
    /// <summary>in_station_id (varchar) 字段。</summary>
    public string? InStationId { get; set; }
    /// <summary>in_station (varchar) 字段。</summary>
    public string? InStation { get; set; }
    /// <summary>in_time (datetime) 字段。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>out_station_id (varchar) 字段。</summary>
    public string? OutStationId { get; set; }
    /// <summary>out_station (varchar) 字段。</summary>
    public string? OutStation { get; set; }
    /// <summary>out_time (datetime) 字段。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>total_amount (decimal) 字段。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>charge_amount (decimal) 字段。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>dif_amount (decimal) 字段。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>escaped_type (varchar) 字段。</summary>
    public string? EscapedType { get; set; }
    /// <summary>confirm_id (varchar) 字段。</summary>
    public string? ConfirmId { get; set; }
    /// <summary>remark (varchar) 字段。</summary>
    public string? Remark { get; set; }
    /// <summary>back_col1 (varchar) 字段。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>back_col2 (varchar) 字段。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>status (varchar) 字段。</summary>
    public string? Status { get; set; }
    /// <summary>创建人部门名称与昵称拼接展示值，对应 Java Mapper 的 createInfo 列。</summary>
    public string? CreateInfo { get; set; }
    /// <summary>该车牌有效异常流水数量汇总字段。</summary>
    public int? ExceptNum { get; set; }
    /// <summary>该车牌有效异常流水差额金额汇总字段。</summary>
    public decimal? ExceptAmount { get; set; }
    /// <summary>导出/展示用入口时间文本。</summary>
    public string? InTimeStr { get; set; }
    /// <summary>导出/展示用出口时间文本。</summary>
    public string? OutTimeStr { get; set; }
    /// <summary>导入/展示用创建时间文本。</summary>
    public string? CreateTimeStr { get; set; }
}
