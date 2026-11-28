/*
 * @description 组合 CarMonit backend 的 ASP.NET Core Host、中间件、依赖注入和健康检查。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies .NET 10、ASP.NET Core
 */
using System.Text.Json;
using System.Text.Encodings.Web;
using CarMonit.Api.Health;
using CarMonit.Api.Middleware;
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Persistence;
using CarMonit.Infrastructure.Traffic;
using CarMonit.Infrastructure.Redis;
using StackExchange.Redis;
using CarMonit.Application.Traffic;
using System.Net;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    options.JsonSerializerOptions.DictionaryKeyPolicy = null;
});

builder.Services.AddSingleton<IDbConnectionFactory>(services =>
{
    var config = services.GetRequiredService<IConfiguration>();
    return new DbConnectionFactory(
        config["Database:ProviderInvariantName"],
        config.GetConnectionString("Primary"));
});

builder.Services.AddOptions<RedisSharingOptions>()
    .Bind(builder.Configuration.GetSection(RedisSharingOptions.SectionName))
    .Validate(options =>
        !options.Enabled ||
        (!string.IsNullOrWhiteSpace(options.ConnectionString) &&
         !string.IsNullOrWhiteSpace(options.Environment) &&
         !string.IsNullOrWhiteSpace(options.KeyPrefix)),
        "启用 Redis 共享缓存时必须配置连接串、环境名和 KeyPrefix。")
    .Validate(options =>
        options.Database >= 0 && options.MaxSerializedValueBytes is > 0 and <= 10240,
        "Redis 数据库索引或单值容量配置无效。")
    .ValidateOnStart();

var redisOptions = builder.Configuration
    .GetSection(RedisSharingOptions.SectionName)
    .Get<RedisSharingOptions>() ?? new RedisSharingOptions();

if (redisOptions.Enabled)
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    {
        var redisConfiguration = ConfigurationOptions.Parse(redisOptions.ConnectionString);
        redisConfiguration.AbortOnConnectFail = false;
        return ConnectionMultiplexer.Connect(redisConfiguration);
    });
    builder.Services.AddSingleton<ISharedJsonCache, SharedRedisJsonCache>();
}
else
{
    builder.Services.AddSingleton<ISharedJsonCache, DisabledSharedJsonCache>();
    builder.Logging.AddConsole();
}

builder.Services.AddOptions<TrafficApiOptions>()
    .Bind(builder.Configuration.GetSection(TrafficApiOptions.SectionName))
    .Validate(options =>
        Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseAddress) &&
        (baseAddress.IsLoopback || !string.IsNullOrWhiteSpace(options.InternalToken)),
        "远程 car-monit-api 必须配置 TrafficApi:InternalToken。")
    .Validate(options =>
        options.ConnectTimeoutMs > 0 && options.ListReadTimeoutMs > 0 &&
        options.TrailReadTimeoutMs > 0 && options.StatsReadTimeoutMs > 0 &&
        options.ExportSubmitTimeoutMs > 0 && options.ExportStatusTimeoutMs > 0 &&
        options.ExportDownloadTimeoutMs > 0 && options.MaxPageSize is > 0 and <= 100 &&
        options.MaxDays is > 0 and <= 365 && options.RetryCount is >= 0 and <= 3,
        "TrafficApi 的超时、重试或分页配置超出允许范围。")
    .ValidateOnStart();

builder.Services.AddHttpClient<IBigScreenV3ApiClient, BigScreenV3ApiClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = Timeout.InfiniteTimeSpan;
}).ConfigurePrimaryHttpMessageHandler(services =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    return new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromMilliseconds(options.ConnectTimeoutMs),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
});

builder.Services.AddHttpClient<ITrafficExportApiClient, TrafficExportApiClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = Timeout.InfiniteTimeSpan;
}).ConfigurePrimaryHttpMessageHandler(services =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    return new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromMilliseconds(options.ConnectTimeoutMs),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
});

builder.Services.AddHttpClient<ITrafficAggregationApiClient, TrafficAggregationApiClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = Timeout.InfiniteTimeSpan;
}).ConfigurePrimaryHttpMessageHandler(services =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    return new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromMilliseconds(options.ConnectTimeoutMs),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
});

builder.Services.AddHttpClient<ITrafficDataApiClient, TrafficApiClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl, UriKind.Absolute);
    client.Timeout = Timeout.InfiniteTimeSpan;
}).ConfigurePrimaryHttpMessageHandler(services =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<TrafficApiOptions>>().Value;
    return new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromMilliseconds(options.ConnectTimeoutMs),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    };
});

builder.Services.AddScoped<IFullExportApprovalPolicy, DenyUnapprovedFullExportPolicy>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<TrafficDataQueryService>();
builder.Services.AddScoped<BigScreenDataService>();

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
