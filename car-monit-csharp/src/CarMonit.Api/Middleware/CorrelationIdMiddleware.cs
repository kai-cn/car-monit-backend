using System.Diagnostics;

namespace CarMonit.Api.Middleware;

/// <summary>Propagates a safe X-Trace-Id compatible with Java's configured header.</summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    private const string Header = "X-Trace-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var candidate = context.Request.Headers[Header].FirstOrDefault();
        var traceId = IsSafe(candidate)
            ? candidate!
            : Activity.Current?.TraceId.ToString() ?? ActivityTraceId.CreateRandom().ToString();
        context.Response.Headers[Header] = traceId;
        context.Items[Header] = traceId;

        using (logger.BeginScope(new Dictionary<string, object?> { ["TraceId"] = traceId }))
            await next(context);
    }

    private static bool IsSafe(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 128 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
