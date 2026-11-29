/*
 * @description 迁移 Java SysMenuController 的菜单列表、详情、下拉树及角色授权树查询。
 * @author GPT-6
 * @date 2026-11-29 22:05:00
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统菜单管理 HTTP 入口，对应 Java /system/menu。</summary>
/// <param name="service">菜单列表、详情及角色树查询服务。</param>
[ApiController]
[Route("/system/menu")]
public sealed class SysMenuController(ISysMenuService service) : ControllerBase
{
    /// <summary>读取当前登录用户菜单列表；管理员获取全量，普通用户只获取获授权菜单。</summary>
    /// <param name="query">菜单名称、显示状态和菜单状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为菜单平面列表。</returns>
    /// <remarks>
    /// 异常机制：数据库异常和取消通过 Task 传播。
    /// 副作用：只读 sys_menu、sys_role_menu、sys_user_role、sys_role。
    /// </remarks>
    [Authorize(Policy = "perm:system:menu:list")]
    [HttpGet("list")]
    public async Task<ActionResult<AjaxResult>> List(
        [FromQuery] SysMenuQuery query, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var rows = await service.QueryAsync(query, userId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>按菜单主键读取详情。</summary>
    /// <param name="menuId">菜单主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为菜单实体或 null。</returns>
    [Authorize(Policy = "perm:system:menu:query")]
    [HttpGet("{menuId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long menuId, CancellationToken cancellationToken)
    {
        var menu = await service.FindByIdAsync(menuId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(menu));
    }

    /// <summary>获取当前用户可见的菜单下拉树。</summary>
    /// <param name="query">菜单名称、显示状态和菜单状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为 TreeSelect 格式的菜单树。</returns>
    [Authorize]
    [HttpGet("treeselect")]
    public async Task<ActionResult<AjaxResult>> TreeSelect(
        [FromQuery] SysMenuQuery query, CancellationToken cancellationToken)
    {
        var tree = await service.BuildTreeSelectAsync(query, GetUserId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(tree));
    }

    /// <summary>读取当前用户可见菜单和目标角色已选菜单 ID。</summary>
    /// <param name="roleId">目标角色主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult 同级包含 checkedKeys 和 menus。</returns>
    [Authorize]
    [HttpGet("roleMenuTreeselect/{roleId:long}")]
    public async Task<ActionResult<AjaxResult>> RoleMenuTreeSelect(long roleId, CancellationToken cancellationToken)
    {
        var (checkedKeys, menus) = await service.BuildRoleTreeAsync(
            roleId, GetUserId(), cancellationToken).ConfigureAwait(false);
        var result = AjaxResult.Success();
        result["checkedKeys"] = checkedKeys;
        result["menus"] = menus;
        return Ok(result);
    }

    private long GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
            throw new UnauthorizedAccessException("登录会话缺少有效 userId。");
        return userId;
    }
}
