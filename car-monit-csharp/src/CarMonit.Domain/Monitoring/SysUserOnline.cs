/*
 * @description 映射 Java SysUserOnline 在线会话列表字段。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>当前在线会话信息，对应 Java SysUserOnline。</summary>
public sealed class SysUserOnline
{
    /// <summary>Java LoginUser.token，也是 Redis login_tokens 键后缀。</summary>
    public string TokenId { get; init; } = "";
    /// <summary>会话 ID。</summary>
    public string? SessionId { get; init; }
    /// <summary>用户所属部门名称。</summary>
    public string? DeptName { get; init; }
    /// <summary>用户登录名称。</summary>
    public string? UserName { get; init; }
    /// <summary>登录 IP。</summary>
    public string? Ipaddr { get; init; }
    /// <summary>IP 地址归属地。</summary>
    public string? LoginLocation { get; init; }
    /// <summary>浏览器名称。</summary>
    public string? Browser { get; init; }
    /// <summary>操作系统名称。</summary>
    public string? Os { get; init; }
    /// <summary>登录时间（Unix 毫秒，与 Java Long 字段一致）。</summary>
    public long LoginTime { get; init; }
}
