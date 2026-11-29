/*
 * @description 定义后台 MySQL sys_config 的数据访问端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>执行 SysConfig CRUD 和参数键读取的 MySQL 仓储。</summary>
public interface ISysConfigRepository
{
    /// <summary>按筛选条件和分页参数查询配置数据。</summary>
    Task<SysConfigPage> QueryAsync(SysConfigQuery query, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);
    /// <summary>按主键读取参数配置。</summary>
    Task<SysConfig?> FindByIdAsync(long configId, CancellationToken cancellationToken = default);
    /// <summary>按配置键名读取参数配置。</summary>
    Task<SysConfig?> FindByKeyAsync(string configKey, CancellationToken cancellationToken = default);
    /// <summary>判断配置键名是否已经被其他记录占用。</summary>
    Task<bool> ExistsKeyAsync(string configKey, long? exceptConfigId = null,
        CancellationToken cancellationToken = default);
    /// <summary>插入参数配置并返回数据库主键。</summary>
    Task<long> InsertAsync(SysConfig config, CancellationToken cancellationToken = default);
    /// <summary>更新参数配置并返回是否影响一行。</summary>
    Task<bool> UpdateAsync(SysConfig config, CancellationToken cancellationToken = default);
    /// <summary>批量删除指定主键，并返回影响行数。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> configIds, CancellationToken cancellationToken = default);
    /// <summary>读取当前全部配置键，用于精确失效 Java sys_config:* 缓存。</summary>
    Task<IReadOnlyList<string>> GetAllKeysAsync(CancellationToken cancellationToken = default);
}
