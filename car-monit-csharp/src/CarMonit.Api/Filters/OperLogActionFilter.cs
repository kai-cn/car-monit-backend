/*
 * @description 迁移 Java LogAspect：捕获标记 action 的请求/响应/异常并异步写入 sys_oper_log。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Domain.Monitoring;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CarMonit.Api.Filters;

/// <summary>全局 MVC 审计过滤器；只处理有 OperLogAttribute 标记的 Action。</summary>
/// <param name="audit">有界异步审计队列。</param>
/// <param name="logger">过滤器运行异常日志。</param>
public sealed class OperLogActionFilter(
    ISysOperLogAudit audit,
    ILogger<OperLogActionFilter> logger) : IAsyncActionFilter
{
    /// <inheritdoc/>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var attribute = context.ActionDescriptor.EndpointMetadata.OfType<OperLogAttribute>().LastOrDefault()
            ?? context.Controller.GetType().GetCustomAttributes(typeof(OperLogAttribute), true)
                .OfType<OperLogAttribute>().FirstOrDefault();
        if (attribute is null)
        {
            await next().ConfigureAwait(false);
            return;
        }

        var requestSnapshot = attribute.SaveRequestData
            ? OperLogPayloadSanitizer.SanitizeArguments(context.ActionArguments, attribute.ExcludeParamNames)
            : "";
        ActionExecutedContext? executed = null;
        try
        {
            executed = await next().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                var exception = executed?.Exception;
                var responseStatus = context.HttpContext.Response.StatusCode;
                var failed = (exception is not null && !executed!.ExceptionHandled) ||
                             responseStatus >= StatusCodes.Status400BadRequest;
                var user = context.HttpContext.User;
                var actionDescriptor = context.ActionDescriptor as Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor;
                var entry = new SysOperLog
                {
                    Title = Limit(attribute.Title, 100),
                    BusinessType = (int)attribute.BusinessType,
                    Method = Limit($"{actionDescriptor?.ControllerTypeInfo.FullName}.{actionDescriptor?.MethodInfo.Name}()", 255),
                    RequestMethod = context.HttpContext.Request.Method,
                    OperatorType = (int)attribute.OperatorType,
                    OperName = Limit(user.Identity?.Name, 64),
                    DeptName = Limit(user.FindFirst("ruoyi:dept_name")?.Value, 64),
                    OperUrl = Limit(context.HttpContext.Request.Path.Value, 255),
                    OperIp = Limit(context.HttpContext.Connection.RemoteIpAddress?.ToString(), 128),
                    OperLocation = "",
                    OperParam = Limit(requestSnapshot, 2000),
                    JsonResult = attribute.SaveResponseData
                        ? Limit(OperLogPayloadSanitizer.SanitizeResponse(GetResultValue(executed?.Result)), 2000)
                        : "",
                    Status = failed ? 1 : 0,
                    ErrorMsg = failed
                        ? Limit(exception?.GetBaseException().Message ?? $"HTTP {responseStatus}", 2000)
                        : "",
                    OperTime = DateTime.Now
                };

                if (!audit.TryEnqueue(entry, context.HttpContext.RequestAborted))
                    logger.LogWarning("操作审计队列未接收记录；Action={Action}", context.ActionDescriptor.DisplayName);
            }
            catch (Exception auditException)
            {
                // NOTE: 审计管道故障不能覆盖业务 Action 的真实结果。
                logger.LogError(auditException, "生成 sys_oper_log 审计记录失败；Action={Action}",
                    context.ActionDescriptor.DisplayName);
            }
        }
    }

    private static object? GetResultValue(IActionResult? result) => result switch
    {
        ObjectResult objectResult => objectResult.Value,
        JsonResult jsonResult => jsonResult.Value,
        ContentResult contentResult => contentResult.Content,
        FileResult => "[file]",
        EmptyResult => null,
        _ => result?.ToString()
    };

    private static string? Limit(string? value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];
}
