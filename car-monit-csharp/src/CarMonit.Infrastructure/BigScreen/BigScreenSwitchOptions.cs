/*
 * @description 绑定 Java bigscreen.switches.* 的 C# 默认开关配置。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Infrastructure.BigScreen;

/// <summary>大屏统计、预警、位置索引、导出、字典版本、轨迹和审批开关默认值。</summary>
public sealed class BigScreenSwitchOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "BigScreenSwitches";
    /// <summary>统计优先调用 car-monit-api。</summary>
    public bool StatsApiFirst { get; set; } = true;
    /// <summary>实时预警优先调用 API ES 查询。</summary>
    public bool WarningApi { get; set; } = true;
    /// <summary>是否使用位置索引。</summary>
    public bool LocationIndex { get; set; } = true;
    /// <summary>是否启用 V3 异步导出。</summary>
    public bool ExportV3 { get; set; } = true;
    /// <summary>是否启用字典版本协同。</summary>
    public bool DictVersion { get; set; } = true;
    /// <summary>是否优先通过 API 查询轨迹。</summary>
    public bool TrailApi { get; set; } = true;
    /// <summary>是否允许全字段导出审批通过的任务。</summary>
    public bool ExportApproval { get; set; }
    /// <summary>是否将 API 轨迹点物化到后台本地表。</summary>
    public bool TrailMaterialize { get; set; }
}
