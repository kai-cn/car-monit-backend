/*
 * @description 定义与 SysConfigMapper.selectConfigList 对应的筛选和分页请求。
 * @author GPT-6
 * @date 2026-11-29
 */
namespace CarMonit.Application.Configuration;

/// <summary>参数配置查询条件；分页值由服务端统一裁剪到安全范围。</summary>
public sealed class SysConfigQuery
{
    /// <summary>按参数名称模糊检索。</summary>
    public string? ConfigName { get; set; }
    /// <summary>按内置标志精确过滤。</summary>
    public string? ConfigType { get; set; }
    /// <summary>按键名模糊检索。</summary>
    public string? ConfigKey { get; set; }
    /// <summary>创建时间起始日，包含边界。</summary>
    public DateTime? BeginTime { get; set; }
    /// <summary>创建时间结束日，包含边界。</summary>
    public DateTime? EndTime { get; set; }
}

/// <summary>配置分页查询结果。</summary>
/// <param name="Rows">当前页数据。</param>
/// <param name="Total">全部命中记录数。</param>
public sealed record SysConfigPage(IReadOnlyList<CarMonit.Domain.Entities.SysConfig> Rows, long Total);
