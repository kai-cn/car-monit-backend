/*
 * @description 映射管理库 car_suspicious 可疑车辆及轨迹快照元数据。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Vehicles;

/// <summary>可疑车辆审核主档。</summary>
/// <remarks>
/// 该表保存按轨迹聚合生成的可疑车辆候选记录；并非 GaussDB/ES 的历史轨迹事实表。
/// track_josn/track_names 是管理端业务快照；同步任务和人工核实会跨多表写入，必须走独立应用用例。
/// </remarks>
public sealed class CarSuspicious : AuditedEntity
{
    /// <summary>车牌颜色字典编码。</summary>
    public string? PlateColor { get; set; }
    /// <summary>车牌号。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型字典编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种字典编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>车辆轴数。</summary>
    public long? CarNum { get; set; }
    /// <summary>通行标识：1 人工、2 ETC。</summary>
    public string? PassType { get; set; }
    /// <summary>入口收费站 ID。</summary>
    public string? InStationId { get; set; }
    /// <summary>入口收费站名称。</summary>
    public string? InStation { get; set; }
    /// <summary>入口通行时间。</summary>
    public DateTime? InTime { get; set; }
    /// <summary>出口收费站 ID。</summary>
    public string? OutStationId { get; set; }
    /// <summary>出口收费站名称。</summary>
    public string? OutStation { get; set; }
    /// <summary>出口通行时间。</summary>
    public DateTime? OutTime { get; set; }
    /// <summary>首个异常门架 ID。</summary>
    public string? GantryStationId { get; set; }
    /// <summary>首个异常门架名称。</summary>
    public string? GantrytStation { get; set; }
    /// <summary>首个异常门架经过时间。</summary>
    public DateTime? GantryTime { get; set; }
    /// <summary>入口侧抓拍附件 ID 列表。</summary>
    public string? FileIds { get; set; }
    /// <summary>末端异常门架 ID。</summary>
    public string? OutGantryStationId { get; set; }
    /// <summary>末端异常门架名称。</summary>
    public string? OutGantrytStation { get; set; }
    /// <summary>末端异常门架经过时间。</summary>
    public DateTime? OutGantryTime { get; set; }
    /// <summary>末端抓拍附件 ID 列表。</summary>
    public string? OutFileIds { get; set; }
    /// <summary>逃费类型字典编码（允许逗号分隔多个编码）。</summary>
    public string? EscapedType { get; set; }
    /// <summary>逃费类型展示名称。</summary>
    public string? EscapedTypeName { get; set; }
    /// <summary>异常通行门架次数。</summary>
    public long? EscapedNum { get; set; }
    /// <summary>是否确认逃费：0 否、1 是。</summary>
    public string? IsExcept { get; set; }
    /// <summary>人工核实可疑原因。</summary>
    public string? ExceptRemark { get; set; }
    /// <summary>人工核实附件 ID 列表。</summary>
    public string? ExceptFileIds { get; set; }
    /// <summary>人工核实状态：0 未核实、1 已核实。</summary>
    public string? CheckStatus { get; set; }
    /// <summary>管理中心 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>管理中心名称。</summary>
    public string? OrgName { get; set; }
    /// <summary>是否在白名单：0 否、1 是。</summary>
    public string? IsWhite { get; set; }
    /// <summary>白名单原因。</summary>
    public string? WhiteRemark { get; set; }
    /// <summary>白名单附件 ID 列表。</summary>
    public string? WhiteFileIds { get; set; }
    /// <summary>路线编码。</summary>
    public string? RoadCode { get; set; }
    /// <summary>路线名称。</summary>
    public string? RoadName { get; set; }
    /// <summary>路段编码。</summary>
    public string? SectionCode { get; set; }
    /// <summary>路段名称。</summary>
    public string? SectionName { get; set; }
    /// <summary>API 返回的轨迹 ID。</summary>
    public string? TrackId { get; set; }
    /// <summary>Fastjson 轨迹快照，详情/同步流程才读取。</summary>
    public string? TrackJosn { get; set; }
    /// <summary>设备/路段编码快照，用于管理列表范围筛选。</summary>
    public string? TrackNames { get; set; }
    /// <summary>逃费场景说明。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态：0 正常、1 停用或已追缴。</summary>
    public string? Status { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }

    /// <summary>查询范围编码（Mapper 中映射至 track_names contains）。</summary>
    public string? Code { get; set; }
    /// <summary>车牌模糊查询值。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>列表显示创建时间。</summary>
    public string? CreateTimeStr { get; set; }
    /// <summary>核实收费金额合计。</summary>
    public string? ChargeAmount { get; set; }
    /// <summary>核实应缴金额合计。</summary>
    public string? TotalAmount { get; set; }
    /// <summary>核实差额合计。</summary>
    public string? DifAmount { get; set; }
    /// <summary>通行时间范围展示。</summary>
    public string? TxTime { get; set; }
    /// <summary>通行地址范围展示。</summary>
    public string? TxAddress { get; set; }
    /// <summary>门架经过时间范围展示。</summary>
    public string? MjTime { get; set; }
    /// <summary>门架经过地址范围展示。</summary>
    public string? MjAddress { get; set; }
    /// <summary>关联的人工核实明细；仅详情/证明材料查询加载。</summary>
    public IReadOnlyList<CarSuspiciousCheck>? CheckList { get; set; }
}
