/*
 * @description 定义字典数据查询和维护业务端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>字典数据缓存、MySQL 持久化和版本失效业务服务。</summary>
public interface ISysDictDataService
{
    /// <summary>按条件查询字典列表。</summary>
    Task<IReadOnlyList<SysDictData>> QueryAsync(SysDictDataQuery query, CancellationToken cancellationToken = default);
    /// <summary>按条件分页查询字典数据及总数。</summary>
    Task<(IReadOnlyList<SysDictData> Rows, long Total)> QueryPageAsync(
        SysDictDataQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按字典主键读取单项。</summary>
    Task<SysDictData?> FindByIdAsync(long dictCode, CancellationToken cancellationToken = default);
    /// <summary>按类型读取启用字典，优先从 Redis 读取。</summary>
    Task<IReadOnlyList<SysDictData>> FindByTypeAsync(string dictType, CancellationToken cancellationToken = default);
    /// <summary>按逗号分隔多个字典类型读取启用字典。</summary>
    Task<IReadOnlyList<SysDictData>> FindByTypesAsync(string dictTypes, CancellationToken cancellationToken = default);
    /// <summary>按类型和值读取标签。</summary>
    Task<string?> FindLabelAsync(string dictType, string dictValue, CancellationToken cancellationToken = default);
    /// <summary>新增字典数据。</summary>
    Task<long> CreateAsync(SysDictData item, CancellationToken cancellationToken = default);
    /// <summary>修改字典数据并失效旧类型和新类型。</summary>
    Task<bool> UpdateAsync(SysDictData item, CancellationToken cancellationToken = default);
    /// <summary>批量删除字典数据并失效缓存。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> dictCodes, CancellationToken cancellationToken = default);
}
