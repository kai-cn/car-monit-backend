/*
 * @description 迁移 Java SysRoleController 的角色分页、CRUD、菜单授权和数据范围管理。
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
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Persistence;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>系统角色管理入口，对应 Java /system/role。</summary>
/// <param name="service">角色分页、关联菜单授权和自定义数据范围服务。</param>
/// <param name="sessionRefresher">角色资料更新成功后同步当前操作者的 Redis LoginUser 权限快照。</param>
/// <param name="logger">记录角色变更后会话刷新失败的诊断信息。</param>
[ApiController]
[Route("/system/role")]
public sealed class SysRoleController(
    ISysRoleService service,
    IRuoYiLoginSessionRefresher sessionRefresher,
    ILogger<SysRoleController> logger) : ControllerBase
{
    /// <summary>分页查询角色，并通过 @DataScope(deptAlias=d) 限定当前用户可见角色。</summary>
    /// <param name="query">角色名称、权限标识和状态筛选条件。</param>
    /// <param name="beginTime">兼容 Java params.beginTime 的起始日期筛选。</param>
    /// <param name="endTime">兼容 Java params.endTime 的结束日期筛选。</param>
    /// <param name="pageNum">一基页码。</param>
    /// <param name="pageSize">页大小，最大 200。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>RuoYi TableDataInfo。</returns>
    [Authorize(Policy = "perm:system:role:list")]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysRoleQuery query,
        [FromQuery(Name = "params.beginTime")] DateTime? beginTime,
        [FromQuery(Name = "params.endTime")] DateTime? endTime,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.BeginTime ??= beginTime;
        query.EndTime ??= endTime;
        var page = await service.QueryAsync(query, BuildDataScope(), pageNum, pageSize, cancellationToken)
            .ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>按角色 ID 查询详情。</summary>
    /// <param name="roleId">角色主键。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为角色实体。</returns>
    [Authorize(Policy = "perm:system:role:query")]
    [HttpGet("{roleId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long roleId, CancellationToken cancellationToken)
    {
        var role = await service.FindByIdAsync(roleId, BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(role));
    }

    /// <summary>获取当前 DataScope 可见的角色下拉选项。</summary>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为角色列表。</returns>
    [Authorize(Policy = "perm:system:role:query")]
    [HttpGet("optionselect")]
    public async Task<ActionResult<AjaxResult>> OptionSelect(CancellationToken cancellationToken)
    {
        var rows = await service.FindAllAsync(BuildDataScope(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(rows));
    }

    /// <summary>兼容 Java selectlist 角色下拉路由。</summary>
    /// <param name="query">角色可选筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>AjaxResult.data 为当前数据范围内的角色列表。</returns>
    [Authorize]
    [HttpGet("selectlist")]
    public async Task<ActionResult<AjaxResult>> SelectList(
        [FromQuery] SysRoleQuery query, CancellationToken cancellationToken)
    {
        var page = await service.QueryAsync(query, BuildDataScope(), 1, 200, cancellationToken)
            .ConfigureAwait(false);
        return Ok(AjaxResult.Success(page.Rows));
    }

    /// <summary>新增角色并在一个数据库事务中写入角色及菜单授权关系。</summary>
    /// <param name="role">角色实体和菜单 ID 集合。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult.data 为新角色 ID。</returns>
    [Authorize(Policy = "perm:system:role:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysRole role, CancellationToken cancellationToken)
    {
        try
        {
            role.CreateBy = User.Identity?.Name;
            var id = await service.CreateAsync(role, cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(id));
        }
        catch (SysRoleConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>更新角色资料及菜单关联；超级管理员角色不可修改。</summary>
    /// <param name="role">必须包含 roleId、角色基本资料和完整菜单 ID 集合。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:role:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysRole role, CancellationToken cancellationToken)
    {
        try
        {
            role.UpdateBy = User.Identity?.Name;
            var updated = await service.UpdateAsync(role, cancellationToken).ConfigureAwait(false);
            if (!updated)
                return Ok(AjaxResult.Error("角色不存在或已删除。"));

            // Java SysRoleController.edit 在更新角色菜单后刷新当前非管理员 LoginUser 的权限快照。
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userName = User.Identity?.Name;
            var sessionUuid = User.FindFirst("ruoyi:session_uuid")?.Value;
            if (userId != "1" &&
                !string.IsNullOrWhiteSpace(userName) &&
                !string.IsNullOrWhiteSpace(sessionUuid))
            {
                var refreshed = await sessionRefresher.RefreshCurrentSessionAsync(
                    sessionUuid, userId ?? "", userName, cancellationToken).ConfigureAwait(false);
                if (!refreshed)
                {
                    // NOTE: The DB role update is already committed. Do not claim rollback; emit a repair signal.
                    logger.LogError(
                        "角色资料已更新，但当前 LoginUser 权限快照刷新失败；UserId={UserId}, Session={SessionUuid}",
                        userId, sessionUuid);
                }
            }

            return Ok(AjaxResult.Success());
        }
        catch (SysRoleConflictException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysRoleForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>更新角色 data_scope/dept_check_strictly 和 sys_role_dept 自定义部门关系。</summary>
    /// <param name="role">必须包含 roleId、dataScope、deptCheckStrictly 和 deptIds。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:role:edit")]
    [HttpPut("dataScope")]
    public async Task<ActionResult<AjaxResult>> DataScope([FromBody] SysRole role, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await service.UpdateDataScopeAsync(role, User.Identity?.Name, cancellationToken)
                .ConfigureAwait(false);
            return Ok(changed ? AjaxResult.Success() : AjaxResult.Error("角色不存在或已删除。"));
        }
        catch (SysRoleForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>修改角色启停状态；超级管理员角色不可被停用或修改状态。</summary>
    /// <param name="role">必须包含 roleId 和 status。</param>
    /// <param name="cancellationToken">MySQL 操作取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:role:edit")]
    [HttpPut("changeStatus")]
    public async Task<ActionResult<AjaxResult>> ChangeStatus([FromBody] SysRole role, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await service.UpdateStatusAsync(role, User.Identity?.Name, cancellationToken)
                .ConfigureAwait(false);
            return Ok(changed ? AjaxResult.Success() : AjaxResult.Error("角色不存在或已删除。"));
        }
        catch (SysRoleForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>批量逻辑删除角色；任何一个角色有用户关联时整批回滚。</summary>
    /// <param name="roleIds">逗号分隔角色主键。</param>
    /// <param name="cancellationToken">MySQL 事务取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:role:remove")]
    [HttpDelete("{roleIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string roleIds, CancellationToken cancellationToken)
    {
        var ids = ParseIds(roleIds);
        if (ids.Count == 0) return Ok(AjaxResult.Error("角色 ID 不能为空或格式无效。"));
        try
        {
            var deleted = await service.DeleteAsync(ids, cancellationToken).ConfigureAwait(false);
            return Ok(deleted > 0 ? AjaxResult.Success(deleted) : AjaxResult.Error());
        }
        catch (SysRoleForbiddenException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (SysRoleInUseException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
        catch (KeyNotFoundException exception)
        {
            return Ok(AjaxResult.Error(exception.Message));
        }
    }

    /// <summary>按 Java SysRole 的 @Excel 列定义导出当前 DataScope 内的 XLSX 角色清单。</summary>
    /// <param name="query">角色名称、权限字符和状态筛选条件。</param>
    /// <param name="cancellationToken">MySQL 查询取消信号。</param>
    /// <returns>Java 注解兼容的角色 XLSX；最多导出 10000 条并读取一条超限探测记录。</returns>
    /// <remarks>
    /// 异常机制：数据库异常和请求取消向 ASP.NET Core 传播。
    /// 副作用：只读数据库并在内存生成工作簿；最多读取 10001 条，不执行数据变更。
    /// </remarks>
    [Authorize(Policy = "perm:system:role:export")]
    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] SysRoleQuery query, CancellationToken cancellationToken)
    {
        var rows = await service.QueryForExportAsync(query, BuildDataScope(), 10_001, cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count > 10_000)
            return BadRequest(AjaxResult.Error("角色导出最多支持10000条，请缩小筛选范围。"));

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("角色数据");
        var headers = new[] { "角色序号", "角色名称", "角色权限", "角色排序", "数据范围", "角色状态" };
        for (var column = 0; column < headers.Length; column++)
            sheet.Cell(1, column + 1).Value = headers[column];

        for (var index = 0; index < rows.Count; index++)
        {
            var role = rows[index];
            var row = index + 2;
            sheet.Cell(row, 1).Value = role.RoleId ?? 0L;
            sheet.Cell(row, 2).Value = role.RoleName;
            sheet.Cell(row, 3).Value = role.RoleKey;
            sheet.Cell(row, 4).Value = role.RoleSort;
            sheet.Cell(row, 5).Value = role.DataScope switch
            {
                "1" => "所有数据权限",
                "2" => "自定义数据权限",
                "3" => "本部门数据权限",
                "4" => "本部门及以下数据权限",
                _ => role.DataScope
            };
            sheet.Cell(row, 6).Value = role.Status switch
            {
                "0" => "正常",
                "1" => "停用",
                _ => role.Status
            };
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns(1, headers.Length).AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "角色数据.xlsx");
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

        // NOTE: 无有效角色数据范围时拒绝返回部门绑定的角色，防止空角色意外获得全量视图。
        if (roles.Count == 0)
            return new RuoYiDataScopeFilter(" AND 1=0", new Dictionary<string, object>());

        return RuoYiDataScopeSqlBuilder.Build(
            roles, userId, User.FindFirst("ruoyi:dept_id")?.Value, "d", null);
    }

    private static IReadOnlyList<long> ParseIds(string input)
    {
        var values = new List<long>();
        foreach (var part in input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return [];
            values.Add(id);
        }
        return values.Distinct().ToArray();
    }

    private static string Csv(string? value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
