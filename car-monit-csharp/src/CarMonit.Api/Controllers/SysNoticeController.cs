/*
 * @description 迁移 Java SysNoticeController 的公告查询、匿名查看和管理维护接口。
 * @author GPT-6
 * @date 2026-11-29 22:30:00
 */
using System.Globalization;
using System.Security.Claims;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Contracts;
using CarMonit.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>通知公告 HTTP 入口，对应 Java /system/notice。</summary>
/// <param name="service">公告查询、维护和去重业务服务。</param>
[ApiController]
[Route("/system/notice")]
public sealed class SysNoticeController(ISysNoticeService service) : ControllerBase
{
    /// <summary>分页查询管理公告列表；Java 原接口只要求已登录，不单独检查菜单权限。</summary>
    [Authorize]
    [HttpGet("list")]
    public async Task<ActionResult<TableDataInfo>> List(
        [FromQuery] SysNoticeQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var page = await service.QueryAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>分页查询已发布公告，强制 status=0。</summary>
    [Authorize]
    [HttpGet("listquery")]
    public async Task<ActionResult<TableDataInfo>> ListQuery(
        [FromQuery] SysNoticeQuery query,
        [FromQuery] int pageNum = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        query.Status = "0";
        var page = await service.QueryAsync(query, pageNum, pageSize, cancellationToken).ConfigureAwait(false);
        var result = TableDataInfo.From(page.Rows, page.Total);
        result.Code = AjaxResult.SuccessCode;
        result.Msg = "查询成功";
        return Ok(result);
    }

    /// <summary>读取登录用户可访问的公告详情。</summary>
    [Authorize]
    [HttpGet("{noticeId:long}")]
    public async Task<ActionResult<AjaxResult>> GetInfo(long noticeId, CancellationToken cancellationToken)
    {
        var notice = await service.FindByIdAsync(noticeId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(notice));
    }

    /// <summary>公开的单条公告详情，行为对应 Java SecurityConfig 的匿名白名单。</summary>
    [AllowAnonymous]
    [HttpGet("view/{noticeId:long}")]
    public async Task<ActionResult<AjaxResult>> View(long noticeId, CancellationToken cancellationToken)
    {
        var notice = await service.FindByIdAsync(noticeId, cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success(notice));
    }

    /// <summary>新增通知；创建人和租户均来自当前认证会话。</summary>
    /// <param name="notice">公告标题、富文本内容、状态、业务对象和备注。</param>
    /// <param name="cancellationToken">MySQL 写入取消信号。</param>
    /// <returns>AjaxResult 业务结果。</returns>
    [Authorize(Policy = "perm:system:notice:add")]
    [HttpPost]
    public async Task<ActionResult<AjaxResult>> Add([FromBody] SysNotice notice, CancellationToken cancellationToken)
    {
        await service.CreateAsync(notice, GetUserId(), GetTenantId(), cancellationToken).ConfigureAwait(false);
        return Ok(AjaxResult.Success());
    }

    /// <summary>修改通知内容和状态；更新人由当前认证主体覆盖。</summary>
    [Authorize(Policy = "perm:system:notice:edit")]
    [HttpPut]
    public async Task<ActionResult<AjaxResult>> Edit([FromBody] SysNotice notice, CancellationToken cancellationToken)
    {
        var updated = await service.UpdateAsync(notice, GetUserId(), cancellationToken).ConfigureAwait(false);
        return Ok(updated ? AjaxResult.Success() : AjaxResult.Error("公告不存在。"));
    }

    /// <summary>按逗号分隔 ID 批量删除通知。</summary>
    [Authorize(Policy = "perm:system:notice:remove")]
    [HttpDelete("{noticeIds}")]
    public async Task<ActionResult<AjaxResult>> Remove(string noticeIds, CancellationToken cancellationToken)
    {
        var ids = new List<long>();
        foreach (var part in noticeIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                return Ok(AjaxResult.Error("公告 ID 不能为空或格式无效。"));
            ids.Add(id);
        }
        if (ids.Count == 0) return Ok(AjaxResult.Error("公告 ID 不能为空或格式无效。"));
        var deleted = await service.DeleteAsync(ids.Distinct().ToArray(), cancellationToken).ConfigureAwait(false);
        return Ok(deleted > 0 ? AjaxResult.Success(deleted) : AjaxResult.Error());
    }

    private string GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(value))
            throw new UnauthorizedAccessException("登录会话缺少 userId。");
        return value;
    }

    private long? GetTenantId()
    {
        var value = User.FindFirst("ruoyi:tenant_id")?.Value;
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    }
}
