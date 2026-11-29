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
using CarMonit.Infrastructure.Configuration;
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


    /// <summary>新增用户，先检查唯一性和 Java 密码策略，再原子保存用户、角色和岗位。</summary>
    /// <param name="user">用户基本资料、初始密码及角色/岗位 ID。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>AjaxResult 业务成功或错误消息。</returns>
    /// <remarks>异常：唯一性和参数错误转为 AjaxResult；数据库错误向 ASP.NET Core 传播。副作用：写入 sys_user、sys_user_role 和 sys_user_post。</remarks>
    [Authorize(Policy = "perm:system:user:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add(
        [FromBody] SysUserMutation user, CancellationToken cancellationToken)
    {
        try
        {
            await service.CreateAsync(user, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success());
        }
        catch (SysUserConflictException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>更新用户资料并以单一 MySQL 事务替换角色、岗位关联。</summary>
    /// <param name="user">用户主键、用户资料和新的关联 ID 列表。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>AjaxResult 业务成功或错误消息。</returns>
    /// <remarks>异常：重复手机号/邮箱、非法输入或管理员保护转为业务错误；数据库异常向上传播。副作用：更新 sys_user 并替换 sys_user_role/sys_user_post。</remarks>
    [Authorize(Policy = "perm:system:user:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit(
        [FromBody] SysUserMutation user, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await service.UpdateAsync(user, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("用户不存在或已删除。"));
        }
        catch (SysUserForbiddenException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (SysUserConflictException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>批量逻辑删除用户并清理角色、岗位关联。</summary>
    /// <param name="userIds">逗号分隔的用户主键。</param>
    /// <param name="cancellationToken">MySQL 事务取消令牌。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    /// <remarks>异常：试图操作超级管理员时返回业务错误；数据库异常传播。副作用：删除关联并将 sys_user.del_flag 设为 1。</remarks>
    [Authorize(Policy = "perm:system:user:remove")]
    [HttpDelete("{userIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string userIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(userIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("用户 ID 不能为空或格式无效。"));
        try
        {
            var affected = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
            return Ok(affected > 0 ? AjaxResult.Success(affected) : AjaxResult.Error());
        }
        catch (SysUserForbiddenException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>修改用户启用/停用状态。</summary>
    /// <param name="request">目标用户主键和状态值。</param>
    /// <param name="cancellationToken">MySQL 更新取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    /// <remarks>异常：超级管理员保护和状态验证转为业务错误；数据库错误传播。副作用：仅更新 sys_user.status、update_by 和 update_time。</remarks>
    [Authorize(Policy = "perm:system:user:edit")]
    [HttpPut("changeStatus")]
    public async Task<ActionResult<AjaxResult>> ChangeStatus(
        [FromBody] SysUserStatusChange request, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await service.ChangeStatusAsync(
                request.UserId, request.Status, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(changed ? AjaxResult.Success() : AjaxResult.Error("用户不存在或已删除。"));
        }
        catch (SysUserForbiddenException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    /// <summary>重置用户密码，按 Java BCryptPasswordEncoder 默认工作因子 10 重新散列。</summary>
    /// <param name="request">目标用户主键和新密码。</param>
    /// <param name="cancellationToken">MySQL 更新取消信号。</param>
    /// <returns>AjaxResult 业务状态，不回传密码散列。</returns>
    /// <remarks>异常：密码复杂度、管理员保护失败返回业务错误；数据库错误传播。副作用：只更新密码散列、update_by 和 update_time。</remarks>
    [Authorize(Policy = "perm:system:user:resetPwd")]
    [HttpPut("resetPwd")]
    public async Task<ActionResult<AjaxResult>> ResetPassword(
        [FromBody] SysUserPasswordReset request, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await service.ResetPasswordAsync(
                request.UserId, request.Password, User.Identity?.Name, cancellationToken).ConfigureAwait(false);
            return Ok(changed ? AjaxResult.Success() : AjaxResult.Error("用户不存在或已删除。"));
        }
        catch (SysUserForbiddenException exception) { return Ok(AjaxResult.Error(exception.Message)); }
        catch (ArgumentException exception) { return Ok(AjaxResult.Error(exception.Message)); }
    }

    private static IReadOnlyList<long> ParseIds(string input)
    {
        var ids = new List<long>();
        foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            ids.Add(id);
        }
        return ids.Distinct().ToArray();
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
