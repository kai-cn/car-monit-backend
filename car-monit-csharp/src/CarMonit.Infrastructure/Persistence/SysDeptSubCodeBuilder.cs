/*
 * @description 复现 Java SysDeptServiceImpl 的根单位和子单位编码序号规则。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;

namespace CarMonit.Infrastructure.Persistence;

/// <summary>构造 sys_dept.sub_code 的 Java 兼容规则。</summary>
public static class SysDeptSubCodeBuilder
{
    /// <summary>按父编码、根节点标志和同级序号构造机构编码。</summary>
    /// <param name="parentCode">父部门 sub_code；根节点忽略此值。</param>
    /// <param name="isRoot">是否为顶级单位。</param>
    /// <param name="sequence">同级序号，从 1 开始。</param>
    /// <returns>根节点为 00 + 序号；子节点追加 -001/-010/-100 形式后缀。</returns>
    /// <exception cref="ArgumentOutOfRangeException">序号小于 1 时抛出。</exception>
    /// <exception cref="ArgumentException">非根节点缺少父机构编码时抛出。</exception>
    public static string Build(string? parentCode, bool isRoot, int sequence)
    {
        if (sequence <= 0)
            throw new ArgumentOutOfRangeException(nameof(sequence), "机构编码同级序号必须从 1 开始。");

        var number = sequence.ToString(CultureInfo.InvariantCulture);
        if (isRoot)
        {
            // Java legacy: "00" + (同级数量 + 1)，根级第 10 个编码为 0010。
            return "00" + number;
        }

        if (string.IsNullOrWhiteSpace(parentCode))
            throw new ArgumentException("非根部门必须提供父部门 sub_code。", nameof(parentCode));

        var suffix = sequence switch
        {
            < 10 => "00" + number,
            < 100 => "0" + number,
            _ => number
        };
        return parentCode + "-" + suffix;
    }
}
