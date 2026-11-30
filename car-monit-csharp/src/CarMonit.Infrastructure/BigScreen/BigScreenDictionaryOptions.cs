/*
 * @description 配置 car-monit-api 大屏维表路由；必须由 API 实际 controller 契约填入。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Infrastructure.BigScreen;

/// <summary>大屏维表 HTTP API 路径配置。</summary>
public sealed class BigScreenDictionaryOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "BigScreenDictionaryApi";
    /// <summary>查询路线/路段字典的 API 路径；空值表示未配置，调用时 fail-closed。</summary>
    public string SectionListPath { get; set; } = "";
    /// <summary>查询收费站维表的 API 路径；空值表示未配置。</summary>
    public string TollListPath { get; set; } = "";
    /// <summary>查询门架维表的 API 路径；空值表示未配置。</summary>
    public string GantryListPath { get; set; } = "";
    /// <summary>查询服务区维表的 API 路径；空值表示未配置。</summary>
    public string ServiceAreaListPath { get; set; } = "";
    /// <summary>查询管理中心/组织维表的 API 路径；空值表示未配置。</summary>
    public string OrganizationListPath { get; set; } = "";
    /// <summary>HTTP 读取超时毫秒数。</summary>
    public int ReadTimeoutMs { get; set; } = 3000;
}
