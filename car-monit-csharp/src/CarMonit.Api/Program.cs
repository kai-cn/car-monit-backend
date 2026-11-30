/*
 * @description 组合 CarMonit backend 的 ASP.NET Core Host、中间件、依赖注入和健康检查。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 * @dependencies .NET 10、ASP.NET Core
 */
using System.Text.Json;
using System.Data.Common;
using System.Text.Encodings.Web;
using CarMonit.Api.Health;
using CarMonit.Api.Filters;
using CarMonit.Api.Middleware;
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Persistence;
using CarMonit.Infrastructure.Configuration;
using CarMonit.Infrastructure.Traffic;
using CarMonit.Infrastructure.Redis;
using CarMonit.Infrastructure.Monitoring;
using CarMonit.Infrastructure.BigScreen;
using StackExchange.Redis;
using CarMonit.Application.Traffic;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using CarMonit.Infrastructure.Security;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options => options.Filters.AddService<OperLogActionFilter>()).AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
    options.JsonSerializerOptions.DictionaryKeyPolicy = null;
});

// NOTE: 后台业务库是 MySQL；GaussDB 大表通过 car-monit-api HTTP 查询。
DbProviderFactories.RegisterFactory("MySqlConnector", MySqlConnectorFactory.Instance);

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
    builder.Services.AddSingleton<IExportRateLimiter, RedisExportRateLimiter>();
    builder.Services.AddSingleton<ICarInfoSnapshotReader, RuoYiRedisCarInfoSnapshotReader>();
    builder.Services.AddSingleton<IRedisCacheMonitorService, RedisCacheMonitorService>();
    builder.Services.AddScoped<ICarInfoRedisSnapshotRefresher, RuoYiRedisCarInfoSnapshotRefresher>();
    builder.Services.AddSingleton<ISysConfigCache, RuoYiRedisSysConfigCache>();
    builder.Services.AddSingleton<ISysDictDataCache, RuoYiRedisSysDictDataCache>();
    builder.Services.AddSingleton<ICarWarningRuleCache, RuoYiRedisCarWarningRuleCache>();
    builder.Services.AddSingleton<ICarWhiteInfoCache, RuoYiRedisCarWhiteInfoCache>();
    builder.Services.AddSingleton<ICarWarningInfoCache, RuoYiRedisCarWarningInfoCache>();
    builder.Services.AddSingleton<IDictVersionService, RuoYiDictVersionService>();
    builder.Services.AddSingleton<RuoYiRedisSessionStore>();
    builder.Services.AddSingleton<IRuoYiOnlineSessionService, RuoYiOnlineSessionService>();
    builder.Services.AddSingleton<IRuoYiSessionStore>(services => services.GetRequiredService<RuoYiRedisSessionStore>());
    builder.Services.AddSingleton<IRuoYiLoginStateStore>(services => services.GetRequiredService<RuoYiRedisSessionStore>());
    builder.Services.AddSingleton<Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck, RedisConnectivityHealthCheck>();
}
else
{
    builder.Services.AddSingleton<ISharedJsonCache, DisabledSharedJsonCache>();
    builder.Services.AddSingleton<IExportRateLimiter, UnavailableExportRateLimiter>();
    builder.Services.AddSingleton<ICarInfoSnapshotReader, UnavailableCarInfoSnapshotReader>();
    builder.Services.AddSingleton<IRedisCacheMonitorService, DisabledRedisCacheMonitorService>();
    builder.Services.AddScoped<ICarInfoRedisSnapshotRefresher, DisabledCarInfoRedisSnapshotRefresher>();
    builder.Services.AddSingleton<ISysConfigCache, UnavailableSysConfigCache>();
    builder.Services.AddSingleton<ISysDictDataCache, UnavailableSysDictDataCache>();
    builder.Services.AddSingleton<ICarWarningRuleCache, DisabledCarWarningRuleCache>();
    builder.Services.AddSingleton<ICarWhiteInfoCache, DisabledCarWhiteInfoCache>();
    builder.Services.AddSingleton<ICarWarningInfoCache, DisabledCarWarningInfoCache>();
    builder.Services.AddSingleton<IDictVersionService, UnavailableDictVersionService>();
    builder.Services.AddSingleton<UnavailableRuoYiSessionStore>();
    builder.Services.AddSingleton<IRuoYiSessionStore>(services => services.GetRequiredService<UnavailableRuoYiSessionStore>());
    builder.Services.AddSingleton<IRuoYiOnlineSessionService, UnavailableRuoYiOnlineSessionService>();
    builder.Services.AddSingleton<IRuoYiLoginStateStore>(services => services.GetRequiredService<UnavailableRuoYiSessionStore>());
    builder.Logging.AddConsole();
}

builder.Services.AddOptions<RuoYiCaptchaOptions>()
    .Bind(builder.Configuration.GetSection(RuoYiCaptchaOptions.SectionName))
    .Validate(options => options.CaptchaType is "math" or "char",
        "RuoYi:CaptchaType 仅支持 math 或 char。")
    .ValidateOnStart();

builder.Services.AddOptions<RuoYiLoginOptions>()
    .Bind(builder.Configuration.GetSection(RuoYiLoginOptions.SectionName))
    .Validate(options => options.MaxRetryCount is > 0 and <= 20 && options.LockTimeMinutes is > 0 and <= 1440,
        "登录密码重试次数或锁定时长配置无效。")
    .ValidateOnStart();

builder.Services.AddOptions<RuoYiAuthenticationOptions>()
    .Bind(builder.Configuration.GetSection(RuoYiAuthenticationOptions.SectionName))
    .PostConfigure(options =>
    {
        if (string.IsNullOrWhiteSpace(options.JwtSecret))
        {
            options.JwtSecret = builder.Configuration["JWT_SECRET"] ?? "";
        }
    })
    .Validate(options =>
        RuoYiAuthenticationOptions.IsValidJwtSecret(options.JwtSecret) &&
        options.ExpireMinutes is > 0 and <= 1440 &&
        options.RefreshThresholdMinutes is > 0 and < 120,
        "必须通过 Authentication:JwtSecret 或 JWT_SECRET 提供至少 32 字节的 Base64 解码密钥，并配置有效会话期限。")
    .ValidateOnStart();

builder.Services.AddAuthentication("RuoYiJwt")
    .AddScheme<AuthenticationSchemeOptions, RuoYiJwtAuthenticationHandler>("RuoYiJwt", _ => { });
builder.Services.AddSingleton<IAuthorizationPolicyProvider, RuoYiPermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, RuoYiPermissionAuthorizationHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, RuoYiRoleAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    // NOTE: 业务路由默认要求已验证的 Java 兼容会话；health endpoints 单独显式 AllowAnonymous。
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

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

builder.Services.AddOptions<BigScreenDictionaryOptions>()
    .Bind(builder.Configuration.GetSection(BigScreenDictionaryOptions.SectionName))
    .Validate(options => options.ReadTimeoutMs > 0, "BigScreenDictionaryApi.ReadTimeoutMs 必须为正数。")
    .ValidateOnStart();

builder.Services.AddHttpClient<IBigScreenDictionaryApiClient, BigScreenDictionaryApiClient>((services, client) =>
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

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ISysPostRepository, SysPostRepository>();
builder.Services.AddScoped<ISysUserRepository, SysUserRepository>();
builder.Services.AddScoped<ISysUserService, SysUserService>();
builder.Services.AddScoped<ISysUserProfileRepository, SysUserProfileRepository>();
builder.Services.AddScoped<ISysUserProfileService, SysUserProfileService>();
builder.Services.AddScoped<ISysIndexMenuRepository, SysIndexMenuRepository>();
builder.Services.AddScoped<ISysIndexMenuService, SysIndexMenuService>();
builder.Services.AddScoped<ISysMonitorLogRepository, SysMonitorLogRepository>();
builder.Services.AddScoped<OperLogActionFilter>();
builder.Services.AddSingleton<ISysOperLogWriter, SysOperLogWriter>();
builder.Services.AddSingleton<SysOperLogAuditQueue>();
builder.Services.AddSingleton<ISysOperLogAudit>(services => services.GetRequiredService<SysOperLogAuditQueue>());
builder.Services.AddHostedService(services => services.GetRequiredService<SysOperLogAuditQueue>());
builder.Services.AddScoped<ISysMonitorLogService, SysMonitorLogService>();
builder.Services.AddScoped<ISysUpgradeInfoRepository, SysUpgradeInfoRepository>();
builder.Services.AddScoped<ISysUpgradeInfoService, SysUpgradeInfoService>();
builder.Services.AddScoped<ISysPostService, SysPostService>();
builder.Services.AddScoped<ISysDeptRepository, SysDeptRepository>();
builder.Services.AddScoped<ISysDeptService, SysDeptService>();
builder.Services.AddScoped<ISysRoleRepository, SysRoleRepository>();
builder.Services.AddScoped<ISysRoleService, SysRoleService>();
builder.Services.AddScoped<ISysMenuRepository, SysMenuRepository>();
builder.Services.AddScoped<ISysMenuService, SysMenuService>();
builder.Services.AddScoped<ISysNoticeRepository, SysNoticeRepository>();
builder.Services.AddScoped<ISysNoticeService, SysNoticeService>();
builder.Services.AddScoped<ISysConfigRepository, SysConfigRepository>();
builder.Services.AddScoped<ISysConfigService, SysConfigService>();
builder.Services.AddScoped<ISysDictDataRepository, SysDictDataRepository>();
builder.Services.AddScoped<ICarTrackInfoRepository, CarTrackInfoRepository>();
builder.Services.AddScoped<ICarTrackInfoService, CarTrackInfoService>();
builder.Services.AddScoped<ICarTrackInfoExcelService, CarTrackInfoExcelService>();
builder.Services.AddScoped<ICarSuspiciousArchiveRepository, CarSuspiciousArchiveRepository>();
builder.Services.AddScoped<ICarSuspiciousArchiveService, CarSuspiciousArchiveService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICarSuspiciousReviewRepository, CarSuspiciousReviewRepository>();
builder.Services.AddScoped<ICarSuspiciousReviewService, CarSuspiciousReviewService>();
builder.Services.AddScoped<ICarSuspiciousRepository, CarSuspiciousRepository>();
builder.Services.AddScoped<ICarSuspiciousCheckRepository, CarSuspiciousCheckRepository>();
builder.Services.AddScoped<ICarSuspiciousService, CarSuspiciousService>();
builder.Services.AddScoped<ICarSuspiciousCheckService, CarSuspiciousCheckService>();
builder.Services.AddScoped<ICarInfoRepository, CarInfoRepository>();
builder.Services.AddScoped<ICarSplitRecordRepository, CarSplitRecordRepository>();
builder.Services.AddScoped<ICarSplitRecordService, CarSplitRecordService>();
builder.Services.AddScoped<ICarSplitRecordExcelService, CarSplitRecordExcelService>();
builder.Services.AddScoped<ICarRouteInfoRepository, CarRouteInfoRepository>();
builder.Services.AddScoped<ICarRouteInfoService, CarRouteInfoService>();
builder.Services.AddScoped<ICarRouteInfoExcelService, CarRouteInfoExcelService>();
builder.Services.AddScoped<ICarRouteDetailRepository, CarRouteDetailRepository>();
builder.Services.AddScoped<ICarRouteDetailService, CarRouteDetailService>();
builder.Services.AddScoped<ICarRouteDetailExcelService, CarRouteDetailExcelService>();
builder.Services.AddScoped<ICarFeeRecordRepository, CarFeeRecordRepository>();
builder.Services.AddScoped<ICarQueryLogRepository, CarQueryLogRepository>();
builder.Services.AddScoped<ICarQueryLogService, CarQueryLogService>();
builder.Services.AddScoped<ICarQueryLogExcelService, CarQueryLogExcelService>();
builder.Services.AddScoped<ICarFeeRecordService, CarFeeRecordService>();
builder.Services.AddScoped<ICarFeeRecordExcelService, CarFeeRecordExcelService>();
builder.Services.AddScoped<ICarInfoService, CarInfoService>();
builder.Services.AddScoped<ICarInfoExcelService, CarInfoExcelService>();
builder.Services.AddScoped<ICarWarningRuleRepository, CarWarningRuleRepository>();
builder.Services.AddScoped<ICarWarningRuleService, CarWarningRuleService>();
builder.Services.AddScoped<ICarWarningInfoRepository, CarWarningInfoRepository>();
builder.Services.AddScoped<ICarWarningInfoService, CarWarningInfoService>();
builder.Services.AddScoped<ICarWarningInfoExcelService, CarWarningInfoExcelService>();
builder.Services.AddScoped<ICarExceptRecordRepository, CarExceptRecordRepository>();
builder.Services.AddScoped<ICarExceptRecordService, CarExceptRecordService>();
builder.Services.AddScoped<ICarExceptRecordExcelService, CarExceptRecordExcelService>();
builder.Services.AddScoped<ICarExceptRecordImportService, CarExceptRecordImportService>();
builder.Services.AddScoped<ICarAduitFreeRepository, CarAduitFreeRepository>();
builder.Services.AddScoped<ICarConfimFreeRepository, CarConfimFreeRepository>();
builder.Services.AddScoped<ICarAduitFreeService, CarAduitFreeService>();
builder.Services.AddScoped<ICarConfimFreeService, CarConfimFreeService>();
builder.Services.AddScoped<IReplenishmentStatisticsRepository, ReplenishmentStatisticsRepository>();
builder.Services.AddScoped<IReplenishmentStatisticsService, ReplenishmentStatisticsService>();
builder.Services.AddScoped<IReplenishmentExcelService, ReplenishmentExcelService>();
builder.Services.AddScoped<IOdsSzdnTollLookup, OdsSzdnTollLookup>();
builder.Services.AddScoped<ICarWhiteInfoRepository, CarWhiteInfoRepository>();
builder.Services.AddScoped<ICarWhiteInfoService, CarWhiteInfoService>();
builder.Services.AddScoped<ICarWhiteInfoExcelService, CarWhiteInfoExcelService>();
builder.Services.AddScoped<ISysDictDataService, SysDictDataService>();
builder.Services.AddScoped<ISysDictTypeRepository, SysDictTypeRepository>();
builder.Services.AddScoped<ISysDictTypeService, SysDictTypeService>();
builder.Services.AddScoped<IRuoYiLoginUserRepository, RuoYiLoginUserRepository>();
builder.Services.AddScoped<IRuoYiLoginSessionRefresher, RuoYiLoginSessionRefresher>();
builder.Services.AddScoped<IRuoYiLoginService, RuoYiLoginService>();
builder.Services.AddSingleton<RuoYiLoginAuditQueue>();
builder.Services.AddSingleton<IRuoYiLoginAudit>(services => services.GetRequiredService<RuoYiLoginAuditQueue>());
builder.Services.AddHostedService(services => services.GetRequiredService<RuoYiLoginAuditQueue>());
builder.Services.AddScoped<RuoYiCaptchaService>();

builder.Services.AddScoped<IFullExportApprovalPolicy, DenyUnapprovedFullExportPolicy>();
builder.Services.AddMemoryCache();
builder.Services.AddOptions<BigScreenSwitchOptions>()
    .Bind(builder.Configuration.GetSection(BigScreenSwitchOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<MetricsRegistry>();
builder.Services.AddSingleton<IFeatureSwitchService>(services =>
    new FeatureSwitchService(
        services.GetService<IConnectionMultiplexer>(),
        services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisSharingOptions>>(),
        services.GetRequiredService<Microsoft.Extensions.Options.IOptions<BigScreenSwitchOptions>>(),
        services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FeatureSwitchService>>()));
builder.Services.AddSingleton<IServerMonitorService, ServerMonitorService>();
builder.Services.AddOptions<ExportOrchestrationOptions>()
    .Bind(builder.Configuration.GetSection(ExportOrchestrationOptions.SectionName))
    .Validate(options =>
        options.RetentionDays is > 0 and <= 30 &&
        options.SubmitLimitPerHour is > 0 and <= 100 &&
        options.RetryLimitPerHour is > 0 and <= 100 &&
        options.DownloadLimitPerMinute is > 0 and <= 60 &&
        options.DownloadTokenTtlSeconds is > 0 and <= 900,
        "ExportOrchestration 留存、限流或下载令牌参数无效。")
    .PostConfigure(options =>
    {
        if (string.IsNullOrWhiteSpace(options.SigningSecret))
            options.SigningSecret = builder.Configuration["EXPORT_DOWNLOAD_SECRET"] ?? "";
    })
    .ValidateOnStart();

builder.Services.AddSingleton<ExportDownloadTokenService>();
builder.Services.AddScoped<IBigScreenExportService, BigScreenExportService>();
builder.Services.AddScoped<TrafficDataQueryService>();
builder.Services.AddScoped<BigScreenDataService>();
builder.Services.AddScoped<BigScreenCarLocationService>();
builder.Services.AddScoped<IBigScreenDictionaryService, BigScreenDictionaryService>();

builder.Services.AddHealthChecks().AddCheck<DatabaseConnectivityHealthCheck>(
    "database-connectivity", failureStatus: HealthStatus.Unhealthy, tags: ["ready"]);
builder.Services.AddTransient<CorrelationIdMiddleware>();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
app.Run();

/// <summary>供集成测试发现 ASP.NET Core Host 的入口类型。</summary>
public partial class Program
{
}
