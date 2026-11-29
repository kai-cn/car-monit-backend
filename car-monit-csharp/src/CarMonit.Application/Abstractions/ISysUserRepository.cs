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
}
