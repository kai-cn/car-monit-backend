/**
 * @description 组合 CarMonit backend 的 ASP.NET Core Host、中间件、依赖注入和健康检查。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies .NET 10、ASP.NET Core
 */
using System.Text.Json;
using CarMonit.Api.Health;
using CarMonit.Api.Middleware;
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton<IDbConnectionFactory>(services =>
{
    var config = services.GetRequiredService<IConfiguration>();
    return new DbConnectionFactory(
        config["Database:ProviderInvariantName"],
        config.GetConnectionString("Primary"));
});

builder.Services.AddHealthChecks().AddCheck<DatabaseConnectivityHealthCheck>(
    "database-connectivity", failureStatus: HealthStatus.Unhealthy, tags: ["ready"]);
builder.Services.AddTransient<CorrelationIdMiddleware>();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.Run();

/// <summary>供集成测试发现 ASP.NET Core Host 的入口类型。</summary>
public partial class Program
{
}
