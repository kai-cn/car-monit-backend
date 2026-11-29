using CarMonit.Domain.Entities;

namespace CarMonit.Domain.Audit;

/// <summary>映射 car_query_log 后台业务查询审计记录。</summary>
/// <remarks>queryCondition 只允许存放业务筛选条件；调用方不得传入密码、Token、验证码或其他凭据。</remarks>
public sealed class CarQueryLog : AuditedEntity
{
    /// <summary>触发查询的用户 ID 字符串。</summary>
    public string? UserId { get; set; }
    /// <summary>触发查询时的用户显示名称。</summary>
    public string? UserName { get; set; }
    /// <summary>触发查询时观测到的客户端 IP。</summary>
    public string? UserIp { get; set; }
    /// <summary>模块类型编码；现有 Java 约定 1 轨迹单、2 门架拍识、3 门架交易流水。</summary>
    public string? ModelType { get; set; }
    /// <summary>模块操作编码；现有 Java 约定 1 查看、2 导出。</summary>
    public string? MenuPoint { get; set; }
    /// <summary>业务查询条件文本，对应 MySQL TEXT。</summary>
    public string? QueryCondition { get; set; }
    /// <summary>备用字段一。</summary>
    public string? BackCol1 { get; set; }
    /// <summary>备用字段二。</summary>
    public string? BackCol2 { get; set; }
    /// <summary>状态；0 正常，1 停用。</summary>
    public string? Status { get; set; }
    /// <summary>备注。</summary>
    public string? Remark { get; set; }
    /// <summary>查询开始时间，格式 yyyy-MM-dd HH:mm:ss。</summary>
    public string? ApplyTime1 { get; set; }
    /// <summary>查询结束时间，格式 yyyy-MM-dd HH:mm:ss。</summary>
    public string? ApplyTime2 { get; set; }
}
