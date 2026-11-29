/*
 * @description 定义字典类型管理服务。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>字典类型服务负责类型编码唯一、引用保护和缓存/版本失效。</summary>
public interface ISysDictTypeService
{
    /// <summary>按条件分页查询字典类型。</summary>
    Task<(IReadOnlyList<SysDictType> Rows, long Total)> QueryAsync(
        SysDictTypeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取所有可供管理端选择的字典类型。</summary>
    Task<IReadOnlyList<SysDictType>> FindAllAsync(CancellationToken cancellationToken = default);
    /// <summary>按主键读取类型。</summary>
    Task<SysDictType?> FindByIdAsync(long dictId, CancellationToken cancellationToken = default);
    /// <summary>新增唯一类型编码。</summary>
    Task<long> CreateAsync(SysDictType item, CancellationToken cancellationToken = default);
    /// <summary>修改类型编码时在同一事务中重命名关联字典数据。</summary>
    Task<bool> UpdateAsync(SysDictType item, CancellationToken cancellationToken = default);
    /// <summary>仅当所有被删类型均无字典数据引用时执行整批删除。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> dictIds, CancellationToken cancellationToken = default);
    /// <summary>清空所有已知类型的旧 sys_dict Redis 缓存。</summary>
    Task ClearCacheAsync(CancellationToken cancellationToken = default);
}
