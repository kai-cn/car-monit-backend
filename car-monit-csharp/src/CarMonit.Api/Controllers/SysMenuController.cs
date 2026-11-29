/*
 * @description 迁移 Java SysMenuController 的菜单查询、树选择和维护接口。
 * @author GPT-6
 * @date 2026-11-29 22:15:00
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统菜单管理 HTTP 入口，对应 Java /system/menu。</summary>
/// <param name="service">菜单列表、详情、树选择和维护服务。</param>
[ApiController]
[Route("/system/menu")]
public sealed class SysMenuController(ISysMenuService service) : ControllerBase
{
    /// <summary>读取当前登录用户菜单列表；管理员获取全量，普通用户只获取获授权菜单。</summary>
    /// <param name="query">菜单名称、显示状态和菜单状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为菜单平面列表。</returns>
    [Authorize(Policy = "perm:system:menu:list")]
    [HttpGet("list")]
    public async Task<ActionResult<AjaxResult>> List([FromQuery] SysMenuQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(query, GetUserId(), cancellationToken).ConfigureAwait(false);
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
    /// <param name="query">菜单名称、显示和启用状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为 TreeSelect 菜单树。</returns>
    [Authorize]
    [HttpGet("treeselect")]
    public async Task<ActionResult<AjaxResult>> TreeSelect([FromQuery] SysMenuQuery query, CancellationToken cancellationToken)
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
        var (checkedKeys, menus) = await service.BuildRoleTreeAsync(roleId, GetUserId(), cancellationToken).ConfigureAwait(false);
        var result = AjaxResult.Success();
        result["checkedKeys"] = checkedKeys;
        result["menus"] = menus;
        return Ok(result);
    }

    /// <summary>新增菜单；外链必须以 http:// 或 https:// 开头。</summary>
    /// <param name="menu">菜单名称、父节点、路由、组件和权限标识。</param>
    /// <param name="cancellationToken">MySQL 写入取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    /// <remarks>输入和同级重名错误转为业务响应；数据库异常传播。副作用：插入 sys_menu。</remarks>
    [Authorize(Policy = "perm:system:menu:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysMenu menu, CancellationToken cancellationToken)
    {
        try
        {
            await service.CreateAsync(menu, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success());
        }
        catch (SysMenuConflictException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>修改菜单；拒绝同级重名、无效外链和将自身设为父节点。</summary>
    /// <param name="menu">必须包含 menuId 及待修改字段。</param>
    /// <param name="cancellationToken">MySQL 写入取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:menu:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysMenu menu, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await service.UpdateAsync(menu, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("菜单不存在。"));
        }
        catch (SysMenuConflictException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (SysMenuHierarchyException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>删除菜单；存在子菜单或角色引用时拒绝删除。</summary>
    /// <param name="menuId">菜单主键。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:menu:remove")]
    [HttpDelete("{menuId:long}")]
    public async Task<ActionResult<AjaxResult>> Remove(long menuId, CancellationToken cancellationToken)
    {
        var result = await service.DeleteAsync(menuId, cancellationToken).ConfigureAwait(false);
        return result switch
        {
            SysMenuDeleteResult.Deleted => Ok(AjaxResult.Success()),
            SysMenuDeleteResult.NotFound => Ok(AjaxResult.Error("菜单不存在。")),
            SysMenuDeleteResult.HasChildren => Ok(AjaxResult.Error("存在子菜单,不允许删除。")),
            SysMenuDeleteResult.AssignedToRole => Ok(AjaxResult.Error("菜单已分配,不允许删除。")),
            _ => Ok(AjaxResult.Error())
        };
    }

    private long GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || userId <= 0)
            throw new UnauthorizedAccessException("登录会话缺少有效 userId。");
        return userId;
    }
}
