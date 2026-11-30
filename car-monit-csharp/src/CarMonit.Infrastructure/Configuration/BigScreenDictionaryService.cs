/*
 * @description 迁移 Java BigScreenDictService 的“全部”项、路段筛选及设备/组织 VO 查询。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>大屏维表服务；缓存小型字典，维表数据仍由 car-monit-api 持有。</summary>
/// <param name="api">car-monit-api 维表 HTTP 客户端。</param>
/// <param name="cache">共享 Redis JSON cache。</param>
public sealed class BigScreenDictionaryService(
    IBigScreenDictionaryApiClient api,
    ISharedJsonCache cache) : IBigScreenDictionaryService
{
    private static readonly TimeSpan DictionaryTtl = TimeSpan.FromMinutes(10);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BigScreenDictionaryItem>> GetSectionListAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await GetCachedAsync("section", "all", api.GetSectionsAsync, cancellationToken)
            .ConfigureAwait(false);
        var result = new List<BigScreenDictionaryItem>(rows.Count + 1)
        {
            new()
            {
                Code = "all",
                RoadCode = "all",
                RoadName = "全部",
                SectionCode = "all",
                SectionName = "全部",
                Name = "全部"
            }
        };
        result.AddRange(rows);
        return result;
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenDictionaryItem>> GetDeviceListAsync(
        int type, string? sectionCodeList, CancellationToken cancellationToken = default)
    {
        if (type is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(nameof(type), "设备类型只支持收费站(1)、门架(2)、服务区(3)。");
        }

        var normalized = NormalizeSectionCodes(sectionCodeList);
        var cacheId = $"{type}:{normalized ?? "all"}";
        return GetCachedAsync("bigscreen-device", cacheId,
            ct => api.GetDevicesAsync(type, normalized, ct), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<BigScreenDictionaryItem>> GetOrganizationListAsync(
        string? orgCode, CancellationToken cancellationToken = default)
    {
        var normalized = string.IsNullOrWhiteSpace(orgCode) ? null : orgCode.Trim();
        return GetCachedAsync("bigscreen-org", normalized ?? "all",
            ct => api.GetOrganizationsAsync(normalized, ct), cancellationToken);
    }

    private async Task<IReadOnlyList<BigScreenDictionaryItem>> GetCachedAsync(
        string domain, string id,
        Func<CancellationToken, Task<IReadOnlyList<BigScreenDictionaryItem>>> loader,
        CancellationToken cancellationToken)
    {
        try
        {
            var cached = await cache.GetAsync<BigScreenDictionaryItem[]>(domain, id, cancellationToken)
                .ConfigureAwait(false);
            if (cached is not null)
            {
                return cached;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // NOTE: 字典缓存不可用时继续回源 API；字典并非事实流水存储。
        }

        var rows = await loader(cancellationToken).ConfigureAwait(false);
        try
        {
            await cache.SetAsync(domain, id, rows.ToArray(), DictionaryTtl, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // NOTE: API 查询成功时，Redis 写缓存失败不影响页面响应。
        }

        return rows;
    }

    private static string? NormalizeSectionCodes(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Contains("section_all", StringComparison.Ordinal) ||
            value.Contains("all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var codes = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return codes.Length == 0 ? null : string.Join(',', codes);
    }
}
