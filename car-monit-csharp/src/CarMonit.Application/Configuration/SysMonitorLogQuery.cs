/*
 * @description 定义 Java SysLogininforMapper/SysOperLogMapper 查询参数的 C# 绑定模型。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Application.Configuration;

/// <summary>系统登录日志过滤条件。</summary>
public sealed class SysLogininforQuery
{
    /// <summary>账号模糊匹配。</summary>
    public string? UserName { get; set; }
    /// <summary>IP 模糊匹配。</summary>
    public string? Ipaddr { get; set; }
    /// <summary>登录状态精确匹配。</summary>
    public string? Status { get; set; }
    /// <summary>开始日期；Java Mapper 按自然日比较，忽略时分秒。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>结束日期；包含整天，忽略时分秒。</summary>
    public DateTime? EndTime { get; set; }
}

/// <summary>系统操作日志过滤条件。</summary>
public sealed class SysOperLogQuery
{
    /// <summary>操作模块标题模糊匹配。</summary>
    public string? Title { get; set; }
    /// <summary>单个业务类型精确匹配。</summary>
    public int? BusinessType { get; set; }
    /// <summary>业务类型集合；支持多个重复参数或逗号分隔值。</summary>
    public string[]? BusinessTypes { get; set; }
    /// <summary>操作状态精确匹配，0 正常、1 异常。</summary>
    public int? Status { get; set; }
    /// <summary>操作账号模糊匹配。</summary>
    public string? OperName { get; set; }
    /// <summary>开始日期；Java Mapper 按自然日比较。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>结束日期；包含整天。</summary>
    public DateTime? EndTime { get; set; }
}
