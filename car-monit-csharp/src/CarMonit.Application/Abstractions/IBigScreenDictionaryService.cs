/*
 * @description 定义 Java BigScreenDictService 的维表读取和统一 VO 映射用例。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Domain.Monitoring;

namespace CarMonit.Application.Abstractions;

/// <summary>大屏字典列表服务。</summary>
public interface IBigScreenDictionaryService
{
    /// <summary>获取路段选择项，列表首项恒为“全部”。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetSectionListAsync(CancellationToken cancellationToken = default);
    /// <summary>按类型查询收费站/门架/服务区，并应用路段编码限制。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetDeviceListAsync(
        int type, string? sectionCodeList, CancellationToken cancellationToken = default);
    /// <summary>获取当前用户可见的组织列表。</summary>
    Task<IReadOnlyList<BigScreenDictionaryItem>> GetOrganizationListAsync(
        string? orgCode, CancellationToken cancellationToken = default);
}
