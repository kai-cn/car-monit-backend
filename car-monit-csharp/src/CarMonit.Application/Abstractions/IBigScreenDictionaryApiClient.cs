/*
 * @description 定义 car-monit-api 维表 HTTP 查询端口；不允许 backend 扫描维表之外的事实表。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>通过 HTTP 查询大屏字典和设备维表。</summary>
public interface IBigScreenDictionaryApiClient
{
    /// <summary>查询路线/路段基础字典。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetSectionsAsync(CancellationToken cancellationToken = default);
    /// <summary>按收费站、门架或服务区类型查询维表；sectionCodes 为空表示不限制路段。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetDevicesAsync(
        int type, string? sectionCodes, CancellationToken cancellationToken = default);
    /// <summary>按当前组织权限范围查询管理中心/管理所列表。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetOrganizationsAsync(
        string? orgCode, CancellationToken cancellationToken = default);
}
