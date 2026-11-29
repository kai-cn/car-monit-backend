/*
 * @description 定义 RuoYi 登录所需的用户、角色及菜单权限读取端口。
 * @author GPT-6
 * @date 2026-11-29
 */
using CarMonit.Application.Security;

namespace CarMonit.Application.Abstractions;

/// <summary>从后台业务数据库加载 Java UserDetailsServiceImpl 所使用的身份信息。</summary>
public interface IRuoYiLoginUserRepository
{
    /// <summary>按大小写敏感的登录名查询用户和有效授权集合。</summary>
    /// <param name="username">sys_user.user_name。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>用户存在时返回登录资料；不存在时返回 null。</returns>
    /// <remarks>不加载车辆流水大表；只查询 sys_user/sys_dept/sys_role/sys_menu 授权元数据。</remarks>
    Task<RuoYiLoginUserRecord?> FindByUserNameAsync(string username,
        CancellationToken cancellationToken = default);

    /// <summary>按 Java SysMenuMapper 规则获取用户可见动态路由。</summary>
    /// <param name="userId">当前 LoginUser.user.userId。</param>
    /// <param name="cancellationToken">数据库操作取消信号。</param>
    /// <returns>已按菜单层级排序的目录/页面节点列表。</returns>
    Task<IReadOnlyList<CarMonit.Application.Security.RuoYiMenuRecord>> GetRouterMenusAsync(
        string userId, CancellationToken cancellationToken = default);
}
