/*
 * @description 定义 Java SysPostMapper selectPostList 对应的列表筛选条件。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
namespace CarMonit.Application.Configuration;

/// <summary>岗位列表筛选条件；文本字段匹配规则与 Java Mapper 一致。</summary>
public sealed class SysPostQuery
{
    /// <summary>岗位编码包含筛选。</summary>
    /// <value>为空时不添加该条件。</value>
    public string? PostCode { get; set; }

    /// <summary>岗位名称包含筛选。</summary>
    /// <value>为空时不添加该条件。</value>
    public string? PostName { get; set; }

    /// <summary>岗位状态精确筛选。</summary>
    /// <value>0 正常、1 停用；为空时不添加该条件。</value>
    public string? Status { get; set; }
}
