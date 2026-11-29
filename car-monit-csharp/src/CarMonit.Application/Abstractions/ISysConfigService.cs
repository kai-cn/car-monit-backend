/*
 * @description 定义 SysConfig 列表、单项读取和维护操作。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>参数配置业务服务，负责唯一性、内置项保护及缓存一致性。</summary>
public interface ISysConfigService
{
    /// <summary>查询分页列表。</summary>
    Task<SysConfigPage> QueryAsync(SysConfigQuery query, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);
    /// <summary>按主键读取参数配置。</summary>
    Task<SysConfig?> FindByIdAsync(long configId, CancellationToken cancellationToken = default);
    /// <summary>按配置键名读取值；不存在时返回空字符串。</summary>
    Task<string> GetValueByKeyAsync(string configKey, CancellationToken cancellationToken = default);
    /// <summary>新增唯一键名的参数配置。</summary>
    Task<long> CreateAsync(SysConfig config, CancellationToken cancellationToken = default);
    /// <summary>更新参数配置并同步旧键/新键缓存。</summary>
    Task<bool> UpdateAsync(SysConfig config, CancellationToken cancellationToken = default);
    /// <summary>批量删除；含内置配置 Y 时拒绝整批操作。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> configIds, CancellationToken cancellationToken = default);
    /// <summary>精确清除已知的 sys_config Redis 键。</summary>
    Task ClearCacheAsync(CancellationToken cancellationToken = default);
}
