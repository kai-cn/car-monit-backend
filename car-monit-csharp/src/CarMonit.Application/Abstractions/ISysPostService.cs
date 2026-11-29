/*
 * @description 定义 Java SysPostService 的岗位管理业务用例。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>岗位管理业务服务。</summary>
public interface ISysPostService
{
    /// <summary>分页查询岗位列表。</summary>
    Task<(IReadOnlyList<SysPost> Rows, long Total)> QueryAsync(
        SysPostQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>读取匹配条件的全部岗位，供 XLSX 导出使用。</summary>
    Task<IReadOnlyList<SysPost>> QueryAllAsync(SysPostQuery query, CancellationToken cancellationToken = default);

    /// <summary>读取岗位下拉选项。</summary>
    Task<IReadOnlyList<SysPost>> FindAllAsync(CancellationToken cancellationToken = default);

    /// <summary>读取岗位详情。</summary>
    Task<SysPost?> FindByIdAsync(long postId, CancellationToken cancellationToken = default);

    /// <summary>读取用户已选岗位主键。</summary>
    Task<IReadOnlyList<long>> FindPostIdsByUserAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>新增岗位，执行 Java 同等名称/编码唯一性和必填约束。</summary>
    Task<long> CreateAsync(SysPost post, CancellationToken cancellationToken = default);

    /// <summary>修改岗位，执行名称/编码唯一性校验。</summary>
    Task<bool> UpdateAsync(SysPost post, CancellationToken cancellationToken = default);

    /// <summary>批量删除岗位；任一岗位仍有用户关联时整批拒绝。</summary>
    Task<int> DeleteAsync(IReadOnlyList<long> postIds, CancellationToken cancellationToken = default);
}
