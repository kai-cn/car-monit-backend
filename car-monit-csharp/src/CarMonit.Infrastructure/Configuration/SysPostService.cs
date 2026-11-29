/*
 * @description 实现 Java SysPostService 的岗位唯一性、输入校验和分配保护规则。
 * @author GPT-6
 * @date 2026-11-29 20:45:00
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Entities;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>系统岗位管理服务。</summary>
/// <param name="repository">MySQL sys_post 与 sys_user_post 仓储。</param>
public sealed class SysPostService(ISysPostRepository repository) : ISysPostService
{
    /// <inheritdoc/>
    public Task<(IReadOnlyList<SysPost> Rows, long Total)> QueryAsync(
        SysPostQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(
            query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysPost>> QueryAllAsync(
        SysPostQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAllAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<SysPost>> FindAllAsync(CancellationToken cancellationToken = default) =>
        repository.FindAllAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<SysPost?> FindByIdAsync(long postId, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(postId, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<long>> FindPostIdsByUserAsync(
        long userId, CancellationToken cancellationToken = default) =>
        repository.FindPostIdsByUserAsync(userId, cancellationToken);

    /// <inheritdoc/>
    public async Task<long> CreateAsync(SysPost post, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(post);
        Validate(post);
        if (await repository.FindByNameAsync(post.PostName, cancellationToken).ConfigureAwait(false) is not null)
            throw new SysPostConflictException($"新增岗位“{post.PostName}”失败，岗位名称已存在。");
        if (await repository.FindByCodeAsync(post.PostCode, cancellationToken).ConfigureAwait(false) is not null)
            throw new SysPostConflictException($"新增岗位“{post.PostName}”失败，岗位编码已存在。");
        return await repository.InsertAsync(post, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SysPost post, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(post);
        if (!post.PostId.HasValue || post.PostId <= 0)
            throw new ArgumentException("修改岗位必须提供 postId。", nameof(post));
        Validate(post);

        var name = await repository.FindByNameAsync(post.PostName, cancellationToken).ConfigureAwait(false);
        if (name is not null && name.PostId != post.PostId)
            throw new SysPostConflictException($"修改岗位“{post.PostName}”失败，岗位名称已存在。");
        var code = await repository.FindByCodeAsync(post.PostCode, cancellationToken).ConfigureAwait(false);
        if (code is not null && code.PostId != post.PostId)
            throw new SysPostConflictException($"修改岗位“{post.PostName}”失败，岗位编码已存在。");
        return await repository.UpdateAsync(post, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<int> DeleteAsync(
        IReadOnlyList<long> postIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(postIds);
        var ids = postIds.Where(id => id > 0).Distinct().ToArray();
        return repository.DeleteAsync(ids, cancellationToken);
    }

    private static void Validate(SysPost post)
    {
        if (string.IsNullOrWhiteSpace(post.PostCode) || post.PostCode.Length > 64)
            throw new ArgumentException("岗位编码不能为空且不能超过64个字符。", nameof(post.PostCode));
        if (string.IsNullOrWhiteSpace(post.PostName) || post.PostName.Length > 50)
            throw new ArgumentException("岗位名称不能为空且不能超过50个字符。", nameof(post.PostName));
        if (string.IsNullOrWhiteSpace(post.PostSort))
            throw new ArgumentException("显示顺序不能为空。", nameof(post.PostSort));
    }
}

/// <summary>岗位名称或岗位编码重复。</summary>
/// <param name="message">与 Java Controller 业务提示对应的错误消息。</param>
public sealed class SysPostConflictException(string message) : Exception(message);

/// <summary>批量删除中的岗位仍被用户分配。</summary>
/// <param name="postName">岗位名称；不会包含用户个人信息。</param>
public sealed class SysPostInUseException(string postName)
    : InvalidOperationException($"{postName}已分配，不能删除。");
