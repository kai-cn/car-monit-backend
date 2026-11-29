using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>映射 Java car_white_info 车辆白名单档案。</summary>
public sealed class CarWhiteInfo : AuditedEntity
{
    /// <summary>车牌颜色字典编码。</summary>
    public string? PlateColor { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型字典编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种字典编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>核定轴数。</summary>
    public long? CarNum { get; set; }
    /// <summary>相关附件 ID 列表，保留 Java 逗号分隔字符串。</summary>
    public string? FileIds { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>车辆录入人/所属部门显示文本。</summary>
    public string? CreateInfo { get; set; }
    /// <summary>旧后台日期展示使用的格式化创建时间。</summary>
    public string? CreateTimeStr { get; set; }
    /// <summary>车牌号码模糊筛选条件，不映射数据库列。</summary>
    public string? CarNoQuery { get; set; }
}
