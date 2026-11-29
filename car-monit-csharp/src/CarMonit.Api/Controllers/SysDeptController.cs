/*
 * @description 迁移 Java SysDeptController 的部门列表、树选择、CRUD 与单位筛选接口。
 * @author GPT-6
 * @date 2026-11-29
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Application.Security;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using CarMonit.Infrastructure.Persistence;
using CarMonit.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统部门/单位树维护入口，对应 Java /system/dept。</summary>
/// <param name="service">部门树、租户编码和删除保护业务服务。</param>
[ApiController]
[Route("/system/dept")]
public sealed class SysDeptController(ISysDeptService service) : ControllerBase
{
    /// <summary>获取当前用户 DataScope 范围内的部门列表。</summary>
    /// <param name="query">部门名称、状态、父部门、单位和租户筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为部门平面列表。</returns>
    [Authorize(Policy = "perm:system:dept:list")]
    [HttpGet("list")]
    public async Task<ActionResult<AjaxResult>> List(
        [FromQuery] SysDeptQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(query, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>兼容 Java getList 列表接口；仍然应用登录主体的 DataScope。</summary>
    /// <param name="query">部门筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为部门平面列表。</returns>
    [Authorize]
    [HttpGet("getList")]
    public async Task<ActionResult<AjaxResult>> GetList(
        [FromQuery] SysDeptQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(query, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>查询部门列表并排除指定节点及其后代。</summary>
    /// <param name="deptId">需要排除的部门 ID。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为过滤后的部门平面列表。</returns>
    [Authorize(Policy = "perm:system:dept:list")]
    [HttpGet("list/exclude/{deptId:long}")]
    public async Task<ActionResult<AjaxResult>> ExcludeChild(long deptId, CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(new SysDeptQuery(), BuildDataScope(), cancellationToken)
            .ConfigureAwait(false);
        var filtered = rows.Where(item =>
            item.DeptId != deptId &&
            !(item.Ancestors?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(deptId.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal) ?? false))
            .ToArray();
        return Ok(AjaxResult.Success(filtered));
    }

    /// <summary>按部门 ID 查询详情；限制在当前登录主体可访问的组织范围内。</summary>
    /// <param name="deptId">部门主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为部门实体或 null。</returns>
    [Authorize(Policy = "perm:system:dept:query")]
    [HttpGet("{deptId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long deptId, CancellationToken cancellationToken)
    {
        var item = await service.FindByIdAsync(deptId, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(item));
    }

    /// <summary>获取部门下拉树列表。</summary>
    /// <param name="query">部门筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为 id/label/children 树结构。</returns>
    [Authorize]
    [HttpGet("treeselect")]
    public async Task<ActionResult<AjaxResult>> TreeSelect(
        [FromQuery] SysDeptQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.BuildTreeSelectAsync(query, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>按 Java legacy flag 解析本单位、上级单位、单位或当前部门树。</summary>
    /// <param name="query">flag、当前租户、单位编码等筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为下拉树。</returns>
    [Authorize]
    [HttpGet("treeselectNew")]
    public async Task<ActionResult<AjaxResult>> TreeSelectNew(
        [FromQuery] SysDeptQuery query, CancellationToken cancellationToken)
    {
        var tenantId = User.FindFirst("ruoyi:tenant_id")?.Value;
        var epsId = User.FindFirst("ruoyi:eps_id")?.Value;
        switch (query.Flag)
        {
            case "myDept":
            case "myDeptCg":
                query.TenantId = ParseNullableLong(tenantId);
                break;
            case "sjzbDept":
            case "sjzbDeptCg":
                query.DataId = tenantId;
                break;
            case "isUint":
                query.IsUint = "1";
                break;
            case "allDept":
                break;
            case "onlyMyDept":
                query.DeptId = ParseNullableLong(epsId);
                break;
            default:
                query.DeptId = -1;
                break;
        }

        var rows = await service.BuildTreeSelectAsync(query, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>获取角色部门授权树及已选部门 ID。</summary>
    /// <param name="roleId">角色主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult 同级包含 checkedKeys 与 depts。</returns>
    [Authorize]
    [HttpGet("roleDeptTreeselect/{roleId:long}")]
    public async Task<ActionResult<AjaxResult>> RoleDeptTreeSelect(long roleId, CancellationToken cancellationToken)
    {
        var (checkedKeys, departments) = await service.BuildRoleTreeAsync(
            roleId, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        var result = AjaxResult.Success();
        result["checkedKeys"] = checkedKeys;
        result["depts"] = departments;
        return Ok(result);
    }

    /// <summary>新增部门，校验同一父部门下名称唯一并由仓储生成机构编码与租户 ID。</summary>
    /// <param name="dept">部门实体；parentId 缺省时新增顶级单位。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult.data 为新部门主键。</returns>
    [Authorize(Policy = "perm:system:dept:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysDept dept, CancellationToken cancellationToken)
    {
        try
        {
            dept.CreateBy = User.Identity?.Name;
            var id = await service.CreateAsync(dept, BuildDataScope(), cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(id));
        }
        catch (SysDeptConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysDeptParentNotFoundException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysDeptHierarchyException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>修改部门，并同步更新子树层级、机构编码与租户归属。</summary>
    /// <param name="dept">必须包含 deptId 和部门名称。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务操作结果。</returns>
    [Authorize(Policy = "perm:system:dept:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysDept dept, CancellationToken cancellationToken)
    {
        try
        {
            dept.UpdateBy = User.Identity?.Name;
            var updated = await service.UpdateAsync(dept, BuildDataScope(), cancellationToken).ConfigureAwait(false);
            return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("部门不存在或不在当前数据范围内。"));
        }
        catch (SysDeptConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysDeptParentNotFoundException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysDeptHierarchyException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysDeptDisableConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>删除部门；存在子部门或有效用户时拒绝。</summary>
    /// <param name="deptId">部门主键。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 业务状态。</returns>
    [Authorize(Policy = "perm:system:dept:remove")]
    [HttpDelete("{deptId:long}")]
    public async Task<ActionResult<AjaxResult>> Remove(long deptId, CancellationToken cancellationToken)
    {
        var result = await service.DeleteAsync(deptId, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return result switch
        {
            SysDeptDeleteResult.Deleted => Ok(AjaxResult.Success()),
            SysDeptDeleteResult.NotFound => Ok(AjaxResult.Error("部门不存在或不在当前数据范围内。")),
            SysDeptDeleteResult.HasChildren => Ok(AjaxResult.Error("存在下级部门，不允许删除。")),
            SysDeptDeleteResult.HasUsers => Ok(AjaxResult.Error("部门存在用户，不允许删除。")),
            _ => Ok(AjaxResult.Error())
        };
    }

    /// <summary>获取当前数据范围内的单位列表。</summary>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为 is_uint=1 的部门列表。</returns>
    [Authorize]
    [HttpGet("getCompanyList")]
    public async Task<ActionResult<AjaxResult>> GetCompanyList(CancellationToken cancellationToken)
    {
        var rows = await service.QueryAsync(
            new SysDeptQuery { IsUint = "1" }, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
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

        // NOTE: 无可用角色数据范围时拒绝部门列表查询，避免将空角色误判为全量访问。
        if (roles.Count == 0)
            return new RuoYiDataScopeFilter(" AND 1=0", new Dictionary<string, object>());

        return RuoYiDataScopeSqlBuilder.Build(
            roles,
            userId,
            User.FindFirst("ruoyi:dept_id")?.Value,
            departmentAlias: "d",
            userAlias: null);
    }

    private static long? ParseNullableLong(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
}
