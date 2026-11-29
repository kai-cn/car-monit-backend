/*
 * @description 定义 sys_user 与 sys_dept 联表分页读取的用户数据访问端口。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Entities;

namespace CarMonit.Application.Abstractions;

/// <summary>用户管理读取仓储；DataScope 由认证层计算并以参数化片段传入。</summary>
public interface ISysUserRepository
{
    /// <summary>按 Java selectUserList 条件和 DataScope 分页查询有效用户。</summary>
    /// <param name="query">用户列表筛选参数。</param>
    /// <param name="dataScope">来自已验证 LoginUser 的部门/本人数据范围。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页最大记录数。</param>
    /// <param name="cancellationToken">MySQL 查询取消令牌。</param>
    /// <returns>当前页的脱敏用户对象及精确总数。</returns>
    /// <remarks>
    /// 异常机制：数据库异常通过 Task 传播；取消通过 OperationCanceledException 传播。
    /// 副作用：只执行 SELECT，不写入用户或关联表；密码与 salt 不进入查询投影。
    /// </remarks>
    Task<(IReadOnlyList<SysUser> Rows, long Total)> QueryAsync(
        SysUserQuery query, RuoYiDataScopeFilter dataScope, int pageNum, int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>新增用户及角色、岗位关系；主记录和关联记录必须在同一事务中提交。</summary>
    /// <param name="user">用户基本资料及角色、岗位 ID。</param>
    /// <param name="passwordHash">已按 Java BCrypt 默认工作因子生成的密码散列。</param>
    /// <param name="actor">当前操作人登录名。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>新用户主键。</returns>
    Task<long> InsertAsync(SysUserMutation user, string passwordHash, string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>更新用户并全量替换角色、岗位关联；所有变更必须在同一事务中提交。</summary>
    /// <param name="user">含 userId、可变字段和新的关联 ID 集合。</param>
    /// <param name="actor">当前操作人登录名。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>是否更新了有效用户。</returns>
    Task<bool> UpdateAsync(SysUserMutation user, string? actor, CancellationToken cancellationToken = default);

    /// <summary>删除用户关联并设置逻辑删除标志。</summary>
    /// <param name="userIds">待删除用户主键集合。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>受影响用户行数。</returns>
    Task<int> DeleteAsync(IReadOnlyList<long> userIds, CancellationToken cancellationToken = default);

    /// <summary>修改有效用户状态。</summary>
    /// <param name="userId">用户主键。</param>
    /// <param name="status">0 正常、1 停用。</param>
    /// <param name="actor">当前操作人登录名。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>是否更新了用户。</returns>
    Task<bool> ChangeStatusAsync(long userId, string status, string? actor, CancellationToken cancellationToken = default);

    /// <summary>更新用户 BCrypt 密码散列，不记录或回传明文密码。</summary>
    /// <param name="userId">用户主键。</param>
    /// <param name="passwordHash">已生成的 BCrypt 密码散列。</param>
    /// <param name="actor">当前操作人登录名。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>是否更新了用户。</returns>
    Task<bool> ResetPasswordAsync(long userId, string passwordHash, string? actor,
        CancellationToken cancellationToken = default);
}
