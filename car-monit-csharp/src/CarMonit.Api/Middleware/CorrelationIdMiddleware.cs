/**
 * @description 在 backend 请求链路中关联 Trace ID，并向调用端回传关联头。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies ASP.NET Core、System.Diagnostics
 */
using System.Diagnostics;

namespace CarMonit.Api.Middleware;

/// <summary>
/// 传播安全格式的 X-Trace-Id，兼容 Java backend 的关联头约定。
/// </summary>
/// <param name="next">下一个 HTTP 中间件委托，不可为 null。</param>
/// <param name="logger">结构化日志记录器，不可为 null。</param>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private const string Header = "X-Trace-Id";

    /// <summary>设置请求关联 ID 并继续执行 HTTP 管道。</summary>
    /// <param name="context">当前 HTTP 请求上下文，不可为 null。</param>
    /// <returns>表示下游中间件完成的异步操作。</returns>
    /// <exception cref="ArgumentNullException">context 为 null 时同步抛出。</exception>
    /// <remarks>
    /// 异常机制：下游中间件异常通过返回的 Task 传播，不在此处吞掉。
    /// 副作用：写入响应头和 HttpContext.Items，并在请求范围内附加 TraceId 日志作用域；不写数据库。
    /// </remarks>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var candidate = context.Request.Headers[Header].FirstOrDefault();
        var traceId = IsSafe(candidate)
            ? candidate!
            : Activity.Current?.TraceId.ToString() ?? ActivityTraceId.CreateRandom().ToString();

        context.Response.Headers[Header] = traceId;
        context.Items[Header] = traceId;

        using (logger.BeginScope(new Dictionary<string, object?> { ["TraceId"] = traceId }))
        {
            await next(context);
        }
    }

    private static bool IsSafe(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Length <= 128 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
