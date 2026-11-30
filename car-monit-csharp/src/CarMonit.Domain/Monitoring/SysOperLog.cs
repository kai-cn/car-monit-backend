/*
 * @description 映射 Java sys_oper_log 操作审计日志记录表。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>系统操作日志，对应 Java SysOperLog。</summary>
public sealed class SysOperLog
{
    /// <summary>操作日志主键。</summary>
    public long OperId { get; init; }
    /// <summary>操作模块标题。</summary>
    public string? Title { get; init; }
    /// <summary>业务类型。</summary>
    public int? BusinessType { get; init; }
    /// <summary>Java 扩展字段中的请求方法签名。</summary>
    public string? Method { get; init; }
    /// <summary>HTTP 请求方法。</summary>
    public string? RequestMethod { get; init; }
    /// <summary>操作人员类别。</summary>
    public int? OperatorType { get; init; }
    /// <summary>操作人员账号。</summary>
    public string? OperName { get; init; }
    /// <summary>操作人员部门名称。</summary>
    public string? DeptName { get; init; }
    /// <summary>请求 URL。</summary>
    public string? OperUrl { get; init; }
    /// <summary>来源 IP。</summary>
    public string? OperIp { get; init; }
    /// <summary>IP 归属地。</summary>
    public string? OperLocation { get; init; }
    /// <summary>请求参数快照；读取权限应仅授予运维管理员。</summary>
    public string? OperParam { get; init; }
    /// <summary>响应参数快照；读取权限应仅授予运维管理员。</summary>
    public string? JsonResult { get; init; }
    /// <summary>操作状态，0 正常、1 异常。</summary>
    public int? Status { get; init; }
    /// <summary>错误消息。</summary>
    public string? ErrorMsg { get; init; }
    /// <summary>操作时间。</summary>
    public DateTime? OperTime { get; init; }
}
