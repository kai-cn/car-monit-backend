/*
 * @description 定义 Java TreeSelect(SysMenu) 的菜单树选择器 JSON 结构。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using System.Text.Json.Serialization;

namespace CarMonit.Domain.Contracts;

/// <summary>与 RuoYi TreeSelect 一致的菜单树选项。</summary>
public sealed class SysMenuTreeSelect
{
    /// <summary>菜单主键。</summary>
    public long Id { get; init; }
    /// <summary>菜单显示名称。</summary>
    public string Label { get; init; } = "";
    /// <summary>子菜单；叶子节点省略该 JSON 字段。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SysMenuTreeSelect>? Children { get; init; }
}
