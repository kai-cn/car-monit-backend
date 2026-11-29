/*
 * @description 定义后台 MySQL sys_dict_type 数据访问端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>字典类型查询、唯一性校验、更新和删除仓储。</summary>
public interface ISysDictTypeRepository
{
    /// <summary>按名称、类型、状态和日期过滤读取字典类型。</summary>
    Task<(IReadOnlyList<SysDictType> Rows, long Total)> QueryAsync(SysDictTypeQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>读取所有字典类型，按创建时间倒序。</summary>
    Task<IReadOnlyList<SysDictType>> FindAllAsync(CancellationToken cancellationToken = default);
    /// <summary>按主键读取类型。</summary>
    Task<SysDictType?> FindByIdAsync(long dictId, CancellationToken cancellationToken = default);
    /// <summary>按类型编码读取类型。</summary>
    Task<SysDictType?> FindByTypeAsync(string dictType, CancellationToken cancellationToken = default);
    /// <summary>判断类型编码是否已被其他主键使用。</summary>
    Task<bool> ExistsTypeAsync(string dictType, long? exceptDictId = null, CancellationToken cancellationToken = default);
    /// <summary>插入类型并返回自增主键。</summary>
    Task<long> InsertAsync(SysDictType item, CancellationToken cancellationToken = default);
    /// <summary>同一 MySQL 事务中更新类型并同步修改全部关联 sys_dict_data.dict_type。</summary>
    Task<bool> UpdateAndRenameDataAsync(SysDictType item, string oldType, CancellationToken cancellationToken = default);
    /// <summary>事务内验证无字典数据引用后批量删除类型。</summary>
    Task<int> DeleteIfUnusedAsync(IReadOnlyList<long> dictIds, CancellationToken cancellationToken = default);
}
