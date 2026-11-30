/*
 * @description 定义大屏管理所、路段、收费站、门架、服务区和组织维表 VO。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Domain.Monitoring;

/// <summary>大屏维表共用项，覆盖 SectionVO、TollGantryFwqVO 和 OrgVO 的交集字段。</summary>
public sealed class BigScreenDictionaryItem
{
    /// <summary>组织/设备/路段编码。</summary>
    public string? Code { get; init; }
    /// <summary>展示名称。</summary>
    public string? Name { get; init; }
    /// <summary>路线编码。</summary>
    public string? RoadCode { get; init; }
    /// <summary>路线名称。</summary>
    public string? RoadName { get; init; }
    /// <summary>路段编码。</summary>
    public string? SectionCode { get; init; }
    /// <summary>路段名称。</summary>
    public string? SectionName { get; init; }
    /// <summary>组织主键。</summary>
    public string? OrgId { get; init; }
    /// <summary>组织编码。</summary>
    public string? OrgCode { get; init; }
    /// <summary>组织名称。</summary>
    public string? OrgName { get; init; }
    /// <summary>设备类型：1 收费站、2 门架、3 服务区。</summary>
    public int? Type { get; init; }
    /// <summary>省级/分公司层级上级编码。</summary>
    public string? ParentCode { get; init; }
}
