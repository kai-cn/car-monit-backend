using CarMonit.Domain.Entities;
using CarMonit.Domain.Vehicles;

namespace CarMonit.Domain.Replenishments;

/// <summary>映射 Java car_confim_free 确认补缴单及前端查询/明细字段。</summary>
public sealed class CarConfimFree : AuditedEntity
{
    /// <summary>车辆档案 ID。</summary>
    public string? CarId { get; set; }
    /// <summary>车牌号码。</summary>
    public string? CarNo { get; set; }
    /// <summary>车型编码。</summary>
    public string? CarType { get; set; }
    /// <summary>车种编码。</summary>
    public string? CarVehicle { get; set; }
    /// <summary>司机名称。</summary>
    public string? LinkName { get; set; }
    /// <summary>联系电话。</summary>
    public string? LinkPhone { get; set; }
    /// <summary>录入单位 ID。</summary>
    public string? OrgId { get; set; }
    /// <summary>录入单位名称。</summary>
    public string? OrgName { get; set; }
    /// <summary>录入人员 ID 集合。</summary>
    public string? UserIds { get; set; }
    /// <summary>录入人员名称集合。</summary>
    public string? UserNames { get; set; }
    /// <summary>录入拆分金额。</summary>
    public decimal? Amount { get; set; }
    /// <summary>处理明细拆分金额合计。</summary>
    public decimal? AduitAmount { get; set; }
    /// <summary>关联异常流水 ID 集合，逗号分隔。</summary>
    public string ExceptIds { get; set; } = "";
    /// <summary>关联逃费类型编码集合。</summary>
    public string? EscapedTypes { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>业务备注。</summary>
    public string? Remark { get; set; }
    /// <summary>状态：0 内部补缴待处理，1 外部补缴。</summary>
    public string? Status { get; set; }
    /// <summary>内部补缴明细列表。</summary>
    public List<CarAduitFree>? CarAduitFreeList { get; set; }
    /// <summary>关联异常流水列表。</summary>
    public List<CarExceptRecord>? CarExceptRecordList { get; set; }
    /// <summary>异常流水应缴金额合计。</summary>
    public decimal? TotalAmount { get; set; }
    /// <summary>异常流水收费金额合计。</summary>
    public decimal? ChargeAmount { get; set; }
    /// <summary>异常流水差额合计。</summary>
    public decimal? DifAmount { get; set; }
    /// <summary>创建时间起始筛选值。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>创建时间结束筛选值。</summary>
    public string? ApplyTime2 { get; set; }
    /// <summary>创建日期开始筛选值。</summary>
    public string? ApplyTime3 { get; set; }
    /// <summary>创建日期结束筛选值。</summary>
    public string? ApplyTime4 { get; set; }
    /// <summary>车牌号包含匹配。</summary>
    public string? CarNoQuery { get; set; }
    /// <summary>确认单 ID 集合。</summary>
    public string? ExceptIdsQuery { get; set; }
    /// <summary>补缴方式：waibu 表示外部补缴。</summary>
    public string? ComfimFreeType { get; set; }
    /// <summary>该车确认补缴单数量。</summary>
    public int? ConfimFreeNum { get; set; }
    /// <summary>该车累计确认金额。</summary>
    public decimal? ConfimFreeAmount { get; set; }
    /// <summary>逃费类型展示筛选值。</summary>
    public string? EscapedType { get; set; }
    /// <summary>统计车辆数量。</summary>
    public int Number { get; set; }
    /// <summary>统计逃费金额。</summary>
    public decimal EscapedAmount { get; set; }
}

/// <summary>按车牌汇总的确认补缴数量和金额。</summary>
public sealed record CarConfimFreeCount(string CarNo,int ConfimFreeNum,decimal ConfimFreeAmount);

/// <summary>确认补缴保存状态。</summary>
public enum CarConfimFreeSaveStatus
{
    /// <summary>保存成功。</summary>
    Saved,
    /// <summary>关联异常流水为空或不存在。</summary>
    MissingExceptionRecords,
    /// <summary>异常流水已被其他有效补缴单引用。</summary>
    AlreadyReplenished,
    /// <summary>内部拆分金额合计与异常流水差额不一致。</summary>
    AmountMismatch,
    /// <summary>待修改的确认单不存在。</summary>
    NotFound
}

/// <summary>确认补缴删除状态。</summary>
public enum CarConfimFreeDeleteStatus
{
    /// <summary>删除成功。</summary>
    Deleted,
    /// <summary>目标确认单不存在。</summary>
    NotFound
}

/// <summary>确认补缴保存结果。</summary>
public sealed record CarConfimFreeSaveResult(CarConfimFreeSaveStatus Status,string? Id);

/// <summary>确认补缴删除结果。</summary>
public sealed record CarConfimFreeDeleteResult(CarConfimFreeDeleteStatus Status,int AffectedRows);
