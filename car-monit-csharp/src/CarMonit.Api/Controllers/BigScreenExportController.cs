/*
 * @description 迁移 Java BigScreenExportController 的 display/full 提交、状态、重试及安全下载路由。
 * @author GPT-6
 * @date 2026-11-30
 */
using System.Security.Claims;
using CarMonit.Api.Filters;
using CarMonit.Application.Abstractions;
using CarMonit.Application.Traffic;
using CarMonit.Domain.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarMonit.Api.Controllers;

/// <summary>大屏导出任务管理控制器；导出文件由 car-monit-api 提供，backend 只代理流。</summary>
/// <param name="exports">导出编排、任务归属、Redis 元数据和下载安全服务。</param>
[ApiController]
[Authorize]
[Route("/manager/bigScreen/export")]
public sealed class BigScreenExportController(IBigScreenExportService exports) : ControllerBase
{
    /// <summary>提交 ES PIT 展示字段导出。</summary>
    /// <param name="request">事实表、时间范围、展示字段和过滤条件。</param>
    /// <param name="cancellationToken">导出提交取消信号。</param>
    /// <returns>异步任务 ID 与当前状态。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [OperLog("大屏导出", CarMonit.Domain.Monitoring.OperLogBusinessType.Export, SaveResponseData = false)]
    [HttpPost("display")]
    public async Task<ActionResult<AjaxResult>> Display(
        [FromBody] TrafficExportRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exports.SubmitDisplayAsync(request, BuildCaller(), cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(result));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, AjaxResult.Error(503, exception.Message));
        }
    }

    /// <summary>
    /// 提交 GaussDB 游标全字段导出。当前完整审批和数据范围流程尚未迁移，安全策略默认拒绝。
    /// </summary>
    /// <param name="request">全字段导出请求。</param>
    /// <param name="cancellationToken">提交请求取消信号。</param>
    /// <returns>当前拒绝原因。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:exportFull")]
    [HttpPost("full")]
    public async Task<ActionResult<AjaxResult>> Full(
        [FromBody] TrafficExportRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exports.SubmitFullAsync(request, BuildCaller(), cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(result));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, AjaxResult.Error(503, exception.Message));
        }
    }

    /// <summary>获取当前用户自己的导出状态。</summary>
    /// <param name="taskId">API taskId。</param>
    /// <param name="cancellationToken">状态轮询取消信号。</param>
    /// <returns>状态、进度、模式及类型。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [HttpGet("status/{taskId}")]
    public async Task<ActionResult<AjaxResult>> Status(string taskId, CancellationToken cancellationToken)
    {
        try
        {
            var value = await exports.GetStatusAsync(taskId, BuildCaller(), cancellationToken).ConfigureAwait(false);
            return Ok(AjaxResult.Success(new { value.Metadata, value.Status }));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(AjaxResult.Error(404, exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
    }

    /// <summary>重新提交失败/取消/暂停的展示字段任务（会生成新 taskId）。</summary>
    /// <param name="taskId">需要重新提交的旧 taskId。</param>
    /// <param name="cancellationToken">重试请求取消信号。</param>
    /// <returns>新导出任务元数据。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [OperLog("大屏导出重试", CarMonit.Domain.Monitoring.OperLogBusinessType.Force, SaveResponseData = false)]
    [HttpPost("{taskId}/retry")]
    public Task<ActionResult<AjaxResult>> Retry(string taskId, CancellationToken cancellationToken) =>
        RetryCoreAsync(taskId, resume: false, cancellationToken);

    /// <summary>按 API 目前支持的能力重新提交原查询；不是字节级断点续传。</summary>
    /// <param name="taskId">需要恢复的旧 taskId。</param>
    /// <param name="cancellationToken">恢复请求取消信号。</param>
    /// <returns>新导出任务元数据，resumeMode=resubmit。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [OperLog("大屏导出恢复", CarMonit.Domain.Monitoring.OperLogBusinessType.Force, SaveResponseData = false)]
    [HttpPost("{taskId}/resume")]
    public Task<ActionResult<AjaxResult>> Resume(string taskId, CancellationToken cancellationToken) =>
        RetryCoreAsync(taskId, resume: true, cancellationToken);

    /// <summary>签发 15 分钟、与 taskId 和当前用户绑定的 HMAC 下载票据。</summary>
    /// <param name="taskId">已经完成的导出任务。</param>
    /// <param name="cancellationToken">签发取消信号。</param>
    /// <returns>下载 URL、令牌和请求头名称；令牌不会放在 query string 中。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [HttpPost("{taskId}/download-url")]
    public async Task<ActionResult<AjaxResult>> DownloadUrl(string taskId, CancellationToken cancellationToken)
    {
        try
        {
            var value = await exports.CreateDownloadInfoAsync(taskId, BuildCaller(), cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(value));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(AjaxResult.Error(404, exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, AjaxResult.Error(503, exception.Message));
        }
    }

    /// <summary>以流方式下载 gzip 文件；必需令牌通过 X-Export-Download-Token 请求头传递。</summary>
    /// <param name="taskId">导出任务 ID。</param>
    /// <param name="cancellationToken">下载连接取消令牌。</param>
    /// <returns>由 API 流式代理的文件内容。</returns>
    [Authorize(Policy = "perm:manager:bigscreen:export")]
    [HttpGet("download/{taskId}")]
    public async Task<IActionResult> Download(string taskId, CancellationToken cancellationToken)
    {
        try
        {
            var token = Request.Headers[ExportDownloadTokenServiceHeader].FirstOrDefault() ?? "";
            var download = await exports.DownloadAsync(taskId, token, BuildCaller(), cancellationToken)
                .ConfigureAwait(false);
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            Response.Headers["Referrer-Policy"] = "no-referrer";
            Response.RegisterForDispose(download);
            return File(download.Content, download.ContentType, download.FileName, enableRangeProcessing: false);
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(AjaxResult.Error(404, exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, AjaxResult.Error(503, exception.Message));
        }
    }

    /// <summary>全字段审批列表暂未迁移；接口明确返回 503，不伪造空列表。</summary>
    [Authorize(Policy = "perm:manager:bigscreen:exportApprove")]
    [HttpGet("approvals")]
    public ActionResult<AjaxResult> Approvals() =>
        StatusCode(StatusCodes.Status503ServiceUnavailable,
            AjaxResult.Error(503, "全字段导出审批工作流尚未迁移；full 导出仍保持安全拒绝。"));

    /// <summary>全字段导出审批尚未迁移；当前请求不会触发任何 API 导出任务。</summary>
    [Authorize(Policy = "perm:manager:bigscreen:exportApprove")]
    [HttpPost("approvals/{requestId}/approve")]
    public ActionResult<AjaxResult> Approve(string requestId) =>
        StatusCode(StatusCodes.Status503ServiceUnavailable,
            AjaxResult.Error(503, "审批工作流尚未迁移；未执行全字段导出。"));

    /// <summary>全字段导出审批尚未迁移；当前请求不会改变审批状态。</summary>
    [Authorize(Policy = "perm:manager:bigscreen:exportApprove")]
    [HttpPost("approvals/{requestId}/reject")]
    public ActionResult<AjaxResult> Reject(string requestId, [FromQuery] string? reason) =>
        StatusCode(StatusCodes.Status503ServiceUnavailable,
            AjaxResult.Error(503, "审批工作流尚未迁移；未改变审批状态。"));

    private async Task<ActionResult<AjaxResult>> RetryCoreAsync(
        string taskId, bool resume, CancellationToken cancellationToken)
    {
        try
        {
            var result = await exports.RetryAsync(taskId, BuildCaller(), resume, cancellationToken)
                .ConfigureAwait(false);
            return Ok(AjaxResult.Success(result));
        }
        catch (KeyNotFoundException exception)
        {
            return NotFound(AjaxResult.Error(404, exception.Message));
        }
        catch (UnauthorizedAccessException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AjaxResult.Error(403, exception.Message));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(AjaxResult.Error(exception.Message));
        }
        catch (InvalidOperationException exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, AjaxResult.Error(503, exception.Message));
        }
    }

    private BigScreenExportCaller BuildCaller()
    {
        var permissions = User.FindAll("ruoyi:permission").Select(claim => claim.Value).ToArray();
        var isAdmin = permissions.Contains("*:*:*", StringComparer.Ordinal);
        return new BigScreenExportCaller(
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "",
            User.Identity?.Name ?? "",
            User.FindFirst("ruoyi:tenant_id")?.Value,
            User.FindFirst("ruoyi:dept_id")?.Value,
            User.FindFirst("ruoyi:org_code")?.Value,
            isAdmin);
    }

    private const string ExportDownloadTokenServiceHeader = "X-Export-Download-Token";
}
