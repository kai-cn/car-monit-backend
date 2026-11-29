/*
 * @description 定义系统用户管理的分页读取用例。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>系统用户管理业务服务。</summary>
public interface ISysUserService
{
    /// <summary>读取认证数据范围内的单个用户资料，供详情表单使用。</summary>
    /// <param name="userId">目标用户主键。</param>
    /// <param name="dataScope">认证上下文中的 DataScope。</param>
    /// <param name="cancellationToken">数据库取消信号。</param>
    /// <returns>可见用户详情；不存在或超出数据范围时为 null。</returns>
    Task<SysUser?> FindByIdAsync(long userId, RuoYiDataScopeFilter dataScope, CancellationToken cancellationToken = default);
    /// <summary>按筛选与认证数据范围分页查询用户。</summary>
    /// <param name="query">用户列表条件。</param>
    /// <param name="dataScope">认证上下文中的 DataScope。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页记录数。</param>
    /// <param name="cancellationToken">数据库取消信号。</param>
    /// <returns>当前页用户行及总记录数。</returns>
    /// <remarks>异步数据库异常和取消通过 Task 传播；此读取用例没有写入副作用。</remarks>
    Task<(IReadOnlyList<SysUser> Rows, long Total)> QueryAsync(
        SysUserQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);
}
