/*
 * @description 定义后台 MySQL sys_dict_data 的数据访问端口。
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>读取和维护系统字典数据。</summary>
public interface ISysDictDataRepository
{
    /// <summary>按字典类型、标签和启用状态查询全量匹配行。</summary>
    /// <param name="query">可组合的精确/包含匹配筛选条件。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>按字典排序升序返回的匹配行；无记录时为空集合。</returns>
    Task<IReadOnlyList<SysDictData>> QueryAsync(SysDictDataQuery query, CancellationToken cancellationToken = default);

    /// <summary>按同一组筛选条件读取一页字典数据并返回完整匹配总数。</summary>
    /// <param name="query">与全量查询相同的筛选条件。</param>
    /// <param name="pageNum">从 1 开始的页码；仓储将小于 1 的值归一为 1。</param>
    /// <param name="pageSize">页容量；实现将其限制在 1 到 200。</param>
    /// <param name="cancellationToken">数据库查询取消信号。</param>
    /// <returns>当前页行和未分页的匹配总数。</returns>
    /// <remarks>计数和当前页在同一连接内顺序执行，但未启用事务隔离快照；并发写入时 total 与 rows 可能来自不同语句时点。</remarks>
    Task<(IReadOnlyList<SysDictData> Rows, long Total)> QueryPageAsync(
        SysDictDataQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);
    /// <summary>按类型查询 status=0 的字典项。</summary>
    Task<IReadOnlyList<SysDictData>> FindActiveByTypeAsync(string dictType, CancellationToken cancellationToken = default);
    /// <summary>按逗号分隔的多个类型查询 status=0 字典项。</summary>
    Task<IReadOnlyList<SysDictData>> FindActiveByTypesAsync(IReadOnlyList<string> dictTypes, CancellationToken cancellationToken = default);
    /// <summary>按字典主键读取。</summary>
    Task<SysDictData?> FindByIdAsync(long dictCode, CancellationToken cancellationToken = default);
    /// <summary>按类型和值读取标签。</summary>
    Task<string?> FindLabelAsync(string dictType, string dictValue, CancellationToken cancellationToken = default);
    /// <summary>统计指定类型已分配的字典数据数量。</summary>
    Task<long> CountByTypeAsync(string dictType, CancellationToken cancellationToken = default);
    /// <summary>新增字典数据。</summary>
    Task<long> InsertAsync(SysDictData item, CancellationToken cancellationToken = default);
    /// <summary>修改字典数据。</summary>
    Task<bool> UpdateAsync(SysDictData item, CancellationToken cancellationToken = default);
    /// <summary>批量删除字典数据并返回影响行数。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> dictCodes, CancellationToken cancellationToken = default);
    /// <summary>获取数据库中所有已知字典类型，用于精确清理旧缓存。</summary>
    Task<IReadOnlyList<string>> GetAllTypesAsync(CancellationToken cancellationToken = default);
}
