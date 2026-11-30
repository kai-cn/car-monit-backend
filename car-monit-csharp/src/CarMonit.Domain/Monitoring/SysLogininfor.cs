/*
 * @description 映射 Java sys_logininfor 登录访问日志记录表。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>系统访问记录，对应 Java SysLogininfor。</summary>
public sealed class SysLogininfor
{
    /// <summary>登录日志主键。</summary>
    public long InfoId { get; init; }
    /// <summary>登录用户账号。</summary>
    public string? UserName { get; init; }
    /// <summary>登录状态，0 成功、1 失败。</summary>
    public string? Status { get; init; }
    /// <summary>客户端 IP 地址。</summary>
    public string? Ipaddr { get; init; }
    /// <summary>IP 归属地。</summary>
    public string? LoginLocation { get; init; }
    /// <summary>浏览器名称。</summary>
    public string? Browser { get; init; }
    /// <summary>操作系统名称。</summary>
    public string? Os { get; init; }
    /// <summary>登录提示消息。</summary>
    public string? Msg { get; init; }
    /// <summary>登录时间。</summary>
    public DateTime? LoginTime { get; init; }
}
