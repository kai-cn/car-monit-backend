/*
 * @description 迁移 Java SysUserController 的受数据权限约束的机构用户列表入口。
 * @author GPT-6
 * @date 2026-11-29 21:00:00
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统用户管理 HTTP 入口，对应 Java /system/user。</summary>
/// <param name="service">用户列表分页与数据范围过滤服务。</param>
/// <param name="roleService">加载可选角色和用户已选角色关系。</param>
/// <param name="postService">加载可选岗位和用户已选岗位关系。</param>
[ApiController]
[Route("/system/user")]
public sealed class SysUserController(
    ISysUserService service,
    ISysRoleService roleService,
    ISysPostService postService) : ControllerBase
{
    /// <summary>查询当前用户 DataScope 范围内的机构用户列表。</summary>
    /// <param name="query">用户账号、状态、部门、单位、角色和创建日期条件。</param>
    /// <param name="beginTime">兼容 Java params.beginTime 日期过滤。</param>
    /// <param name="endTime">兼容 Java params.endTime 日期过滤。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">每页记录数，最大 200。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>Java TableDataInfo 兼容响应。</returns>
    /// <remarks>
    /// 异常机制：服务端数据库异常和取消通过 Task 向 ASP.NET Core 传播。
    /// 副作用：仅读取用户和部门资料；查询投影排除密码及认证 salt。
    /// </remarks>
    [Authorize(Policy = "perm:system:user:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysUserQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        // Java SysUserController.list 强制 userType=1，不能由客户端通过 QueryString 扩大到专家/供应商。
        query.UserType = "1";
        var page = await service.QueryAsync(
            query, BuildDataScope(), pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>按 Java GetInfo 返回用户资料、角色/岗位选项与用户已选关系。</summary>
    /// <param name="userId">可选的目标用户主键；省略时只返回角色和岗位选项。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult 同级包含 roles、posts；详情模式还包含 data、roleIds、postIds。</returns>
    /// <remarks>
    /// 异常机制：数据库异常和取消通过 Task 传播。
    /// 副作用：仅读取用户、角色、岗位及关联记录；用户资料查询应用当前主体的 DataScope。
    /// </remarks>
    [Authorize(Policy = "perm:system:user:query")]
    [HttpGet]
    [HttpGet("{userId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(
        [FromRoute] long? userId, CancellationToken cancellationToken)
    {
        var allScope = new RuoYiDataScopeFilter("", new Dictionary<string, object>());
        var roles = await roleService.FindAllAsync(allScope, cancellationToken).ConfigureAwait(false);
        if (userId != 1)
            roles = roles.Where(role => role.RoleId != 1).ToArray();
        var posts = await postService.FindAllAsync(cancellationToken).ConfigureAwait(false);

        var result = AjaxResult.Success();
        result["roles"] = roles;
        result["posts"] = posts;
        if (userId.HasValue)
        {
            var user = await service.FindByIdAsync(userId.Value, BuildDataScope(), cancellationToken)
                .ConfigureAwait(false);
            var roleIds = await roleService.FindRoleIdsByUserAsync(userId.Value, cancellationToken)
                .ConfigureAwait(false);
            var postIds = await postService.FindPostIdsByUserAsync(userId.Value, cancellationToken)
                .ConfigureAwait(false);
            result["data"] = user;
            result["roleIds"] = roleIds;
            result["postIds"] = postIds;
        }

        return Ok(result);
    }

    private RuoYiDataScopeFilter BuildDataScope()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("登录会话缺少 userId。");
        if (userId == "1")
            return new RuoYiDataScopeFilter("", new Dictionary<string, object>());

        var roles = new List<RuoYiLoginRoleRecord>();
        foreach (var claim in User.FindAll("ruoyi:role_scope"))
        {
            var parts = claim.Value.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 ||
                !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var roleId) ||
                parts[1] is not ("1" or "2" or "3" or "4" or "5"))
                continue;
            roles.Add(new RuoYiLoginRoleRecord(
                roleId.ToString(CultureInfo.InvariantCulture), "", "", "", parts[1], "0", "0"));
        }

        // NOTE: SysUserMapper @DataScope 包含 userAlias=u。空角色不得放宽为全量读取。
        if (roles.Count == 0)
            return new RuoYiDataScopeFilter(" AND 1=0", new Dictionary<string, object>());

        return RuoYiDataScopeSqlBuilder.Build(
            roles, userId, User.FindFirst("ruoyi:dept_id")?.Value, "d", "u");
    }
}
