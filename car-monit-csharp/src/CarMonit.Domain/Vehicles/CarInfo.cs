/**
 * @description 车辆档案查询 DTO，保留 Java CarInfo 的业务筛选字段与对外 JSON 契约。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies System.Text.Json、CarMonit.Domain.Entities
 */
using System.Text.Json;
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>
/// 承载车辆档案、最近通行信息和查询条件。
/// </summary>
/// <remarks>
/// 该类型仅为 Java com.ruoyi.manager.domain.CarInfo 的 DTO 初始映射，不代表数据库实体已迁移。
/// 车牌金额使用 decimal；日期字段按 Java 的 JsonFormat 保留日期/时间精度。
/// </remarks>
public sealed class CarInfo : AuditedEntity
{
    /// <summary>车牌号。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CarNo { get; set; }

    /// <summary>车型。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CarType { get; set; }

    /// <summary>车种。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CarVehicle { get; set; }

    /// <summary>轴数。</summary>
    /// <value>与 Java Long 字段保持可空语义。</value>
    public long? CarNum { get; set; }

    /// <summary>逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? EscapedType { get; set; }

    /// <summary>逃费类型名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? EscapedTypeName { get; set; }

    /// <summary>逃费金额（元）。</summary>
    /// <value>Decimal 金额，避免二进制浮点误差。</value>
    public decimal? EscapedAmount { get; set; }

    /// <summary>逃费次数(反改)。</summary>
    /// <value>与 Java Long 字段保持可空语义。</value>
    public long? EscapedNum { get; set; }

    /// <summary>累计追缴金额（元）。</summary>
    /// <value>Decimal 金额，避免二进制浮点误差。</value>
    public decimal? ReturnAmount { get; set; }

    /// <summary>应缴金额。</summary>
    /// <value>Decimal 金额，避免二进制浮点误差。</value>
    public decimal? TotalAmount { get; set; }

    /// <summary>收费金额。</summary>
    /// <value>Decimal 金额，避免二进制浮点误差。</value>
    public decimal? ChargeAmount { get; set; }

    /// <summary>差额。</summary>
    /// <value>Decimal 金额，避免二进制浮点误差。</value>
    public decimal? DifAmount { get; set; }

    /// <summary>处理单位id。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? AuitOrgId { get; set; }

    /// <summary>处理单位。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? AuitOrgName { get; set; }

    /// <summary>是否在白名单（0否1是）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? IsWhite { get; set; }

    /// <summary>白名单原因。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? WhiteRemark { get; set; }

    /// <summary>图片(附件ids)。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? FileIds { get; set; }

    /// <summary>车辆品牌。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Brand { get; set; }

    /// <summary>车牌颜色（字典：1白色2黑色）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? PlateColor { get; set; }

    /// <summary>车牌类型。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? PlateType { get; set; }

    /// <summary>车辆颜色（字典：1白色2黑色）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CarColor { get; set; }

    /// <summary>数据来源(1?架抓拍2收费站抓拍)3服务区抓拍)4省界抓拍)。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? DataSource { get; set; }

    /// <summary>来源名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? DataSourceName { get; set; }

    /// <summary>最后通行时间。</summary>
    /// <value>按原 Java yyyy-MM-dd 格式映射为日期，不包含时区。</value>
    public DateOnly? LastPassTime { get; set; }

    /// <summary>最后通行图片。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassPicture { get; set; }

    /// <summary>最后通行类型(1?架2收费拍)3服务区)。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassType { get; set; }

    /// <summary>最后通行地址。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassAddress { get; set; }

    /// <summary>最后通行经度。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassLongitude { get; set; }

    /// <summary>最后通行维度。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassLatitude { get; set; }

    /// <summary>驾驶(1上行2下行3未知)。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LastPassCardirection { get; set; }

    /// <summary>管理中心路段id。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? RoadSectionId { get; set; }

    /// <summary>所属路段编码。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? SectionCode { get; set; }

    /// <summary>管理中心路段名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? RoadSectionName { get; set; }

    /// <summary>预计下一个通行时间。</summary>
    /// <value>按原 Java yyyy-MM-dd 格式映射为日期，不包含时区。</value>
    public DateOnly? NextPassTime { get; set; }

    /// <summary>预计下一个通行类型。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? NextPassType { get; set; }

    /// <summary>预计下一个通行地址。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? NextPassAddress { get; set; }

    /// <summary>预计下一个通行经度。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? NextPassLongitude { get; set; }

    /// <summary>预计下一个通行维度。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? NextPassLatitude { get; set; }

    /// <summary>行驶轨迹id。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? TrackId { get; set; }

    /// <summary>行驶轨迹josn。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? TrackJosn { get; set; }

    /// <summary>管理中心id。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? OrgId { get; set; }

    /// <summary>所属管理中心机构编码。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? OrgCode { get; set; }

    /// <summary>管理中心名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? OrgName { get; set; }

    /// <summary>门架编号（分离）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? GantryCode { get; set; }

    /// <summary>所属路线编码。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? RoadCode { get; set; }

    /// <summary>所属路线名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? RoadName { get; set; }

    /// <summary>所属收费站编码。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? TollCode { get; set; }

    /// <summary>所属收费站名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? TollName { get; set; }

    /// <summary>司机名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LinkName { get; set; }

    /// <summary>联系方式。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? LinkPhone { get; set; }

    /// <summary>服务区编码。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Fwqbm { get; set; }

    /// <summary>服务区名称。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Fwqmc { get; set; }

    /// <summary>备用字段1。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? BackCol1 { get; set; }

    /// <summary>备用字段2。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? BackCol2 { get; set; }

    /// <summary>状态（0正常1停用）。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Status { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Remark { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? ApplyTime1 { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? ApplyTime2 { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CarNoQuery { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CreateTimeStr { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? CreateInfo { get; set; }

    /// <summary>备注。</summary>
    /// <value>保留 Java 集合的原始 JSON 结构；尚未迁移 TrailInfo 类型。</value>
    public IReadOnlyList<JsonElement>? TrailList { get; set; }

    /// <summary>备注。</summary>
    /// <value>与 Java String 字段保持可空语义。</value>
    public string? Flag { get; set; }
}
