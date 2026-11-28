/*
 * @description 为旧后台大屏统计和实时预警提供 API-first、Redis 共享缓存及有限 stale 降级。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarMonit.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace CarMonit.Application.Traffic;

/// <summary>迁移 Java BigScreenStatsService / BigScreenRealtimeService 的 API 优先查询用例。</summary>
/// <param name="api">car-monit-api V3 大屏数据客户端。</param>
/// <param name="sharedCache">跨 backend/api 的 JSON Redis 缓存端口。</param>
/// <param name="memoryCache">本机短时缓存，减少 Redis 和 API 请求频率。</param>
/// <param name="logger">结构化日志记录器；日志不包含车牌或原始筛选条件。</param>
/// <remarks>
/// 缓存键必须包含调用方传入的 cacheScope（用户/租户/权限范围指纹），避免不同数据权限主体共享同一结果。
/// 缓存值只保存统计小对象和最多 100 条预警快照，禁止缓存大表流水或导出文件。
/// </remarks>
public sealed class BigScreenDataService(
    IBigScreenV3ApiClient api,
    ISharedJsonCache sharedCache,
    IMemoryCache memoryCache,
    ILogger<BigScreenDataService> logger)
{
    private static readonly JsonSerializerOptions CacheJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan StatsFreshFor = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan StatsStaleFor = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan WarningFreshFor = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WarningStaleFor = TimeSpan.FromMinutes(1);

    /// <summary>获取逃费类型统计，优先 API，Redis 命中后使用短期缓存。</summary>
    /// <param name="cacheScope">当前登录主体的权限范围指纹，不能为空且不得包含敏感身份信息。</param>
    /// <param name="startDate">开始日期，可为空。</param>
    /// <param name="endDate">结束日期，可为空。</param>
    /// <param name="orgId">机构 ID，可为空。</param>
    /// <param name="escapedType">逃费类型，可为空。</param>
    /// <param name="cancellationToken">HTTP 请求取消令牌。</param>
    /// <returns>逃费类型统计列表。</returns>
    public Task<IReadOnlyList<BigScreenEscapeStat>> GetEscapeStatisticsAsync(
        string cacheScope, string? startDate = null, string? endDate = null,
        string? orgId = null, string? escapedType = null,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(cacheScope);
        var id = CreateCacheId(cacheScope, startDate, endDate, orgId, escapedType);
        return GetOrLoadAsync(
            "bigscreen-stats", id, StatsFreshFor, StatsStaleFor,
            ct => api.GetEscapeStatisticsAsync(startDate, endDate, orgId, escapedType, ct),
            cancellationToken);
    }

    /// <summary>获取追缴统计；API 当前不支持机构过滤，未支持的过滤由 API 客户端拒绝。</summary>
    /// <param name="cacheScope">当前登录主体的权限范围指纹。</param>
    /// <param name="startDate">开始日期，可为空。</param>
    /// <param name="endDate">结束日期，可为空。</param>
    /// <param name="orgId">机构 ID；非空时 API 客户端拒绝。</param>
    /// <param name="orgCode">机构编码；非空时 API 客户端拒绝。</param>
    /// <param name="cancellationToken">HTTP 请求取消令牌。</param>
    /// <returns>追缴金额与次数汇总。</returns>
    public Task<BigScreenAuditStat> GetAuditStatisticsAsync(
        string cacheScope, string? startDate = null, string? endDate = null,
        string? orgId = null, string? orgCode = null,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(cacheScope);
        var id = CreateCacheId(cacheScope, startDate, endDate, orgId, orgCode);
        return GetOrLoadAsync(
            "bigscreen-stats", id, StatsFreshFor, StatsStaleFor,
            ct => api.GetAuditStatisticsAsync(startDate, endDate, orgId, orgCode, ct),
            cancellationToken);
    }

    /// <summary>获取堵漏增收统计；API 暂不支持机构或逃费类型范围。</summary>
    /// <param name="cacheScope">当前登录主体的权限范围指纹。</param>
    /// <param name="queryDateType">suo/zhan 统计口径。</param>
    /// <param name="startDate">月份或开始日期。</param>
    /// <param name="applyTime1">范围开始日期。</param>
    /// <param name="applyTime2">范围结束日期。</param>
    /// <param name="orgId">机构 ID；非空时由 API 客户端拒绝。</param>
    /// <param name="orgCode">机构编码；非空时由 API 客户端拒绝。</param>
    /// <param name="escapedType">逃费类型；非空时由 API 客户端拒绝。</param>
    /// <param name="cancellationToken">HTTP 请求取消令牌。</param>
    /// <returns>机构堵漏增收统计。</returns>
    public Task<IReadOnlyList<BigScreenIncomeStat>> GetIncomeStatisticsAsync(
        string cacheScope, string? queryDateType = null, string? startDate = null,
        string? applyTime1 = null, string? applyTime2 = null,
        string? orgId = null, string? orgCode = null, string? escapedType = null,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(cacheScope);
        var id = CreateCacheId(cacheScope, queryDateType, startDate, applyTime1, applyTime2,
            orgId, orgCode, escapedType);
        return GetOrLoadAsync(
            "bigscreen-stats", id, StatsFreshFor, StatsStaleFor,
            ct => api.GetIncomeStatisticsAsync(
                queryDateType, startDate, applyTime1, applyTime2, orgId, orgCode, escapedType, ct),
            cancellationToken);
    }

    /// <summary>获取路段预警 Top-N，默认最近 7 天。</summary>
    /// <param name="cacheScope">当前登录主体的权限范围指纹。</param>
    /// <param name="startTime">开始日期，可为空。</param>
    /// <param name="endTime">结束日期，可为空。</param>
    /// <param name="topN">返回记录数。</param>
    /// <param name="cancellationToken">HTTP 请求取消令牌。</param>
    /// <returns>路段 Top-N 排名。</returns>
    public Task<IReadOnlyList<BigScreenWarningTop>> GetWarningTopAsync(
        string cacheScope, string? startTime = null, string? endTime = null, int topN = 10,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(cacheScope);
        var id = CreateCacheId(cacheScope, startTime, endTime, topN.ToString());
        return GetOrLoadAsync(
            "bigscreen-stats", id, StatsFreshFor, StatsStaleFor,
            ct => api.GetWarningTopAsync(startTime, endTime, topN, ct),
            cancellationToken);
    }

    /// <summary>获取实时车辆预警列表，ES 503 时按旧 backend 语义回退 Redis 快照。</summary>
    /// <param name="cacheScope">当前登录主体的权限范围指纹，必须包含租户/组织权限变化标识。</param>
    /// <param name="query">已完成权限范围收窄的查询条件。</param>
    /// <param name="cancellationToken">HTTP 请求取消令牌。</param>
    /// <returns>预警原始 JSON 列表。</returns>
    /// <remarks>
    /// 异常机制：用户取消会向 API/Redis 传播；4xx/认证错误不使用旧缓存掩盖；API 503/5xx 或网络故障可在 stale TTL 内返回上次快照。
    /// 副作用：可能更新 L1 与 Redis 小型快照；不写事实数据库、不删除 API 的预警数据。
    /// </remarks>
    public Task<IReadOnlyList<JsonElement>> GetWarningListAsync(
        string cacheScope, BigScreenWarningQuery query,
        CancellationToken cancellationToken = default)
    {
        ValidateScope(cacheScope);
        ArgumentNullException.ThrowIfNull(query);
        var id = CreateCacheId(cacheScope, query.RoadCode, query.SectionCode, query.TollCode,
            query.GantryCode, query.ServiceAreaCode, query.EscapedType, query.CarNo,
            query.CaptureType, query.Limit.ToString());
        return GetOrLoadAsync(
            "bigscreen-warning", id, WarningFreshFor, WarningStaleFor,
            ct => api.GetWarningListAsync(query, ct),
            cancellationToken);
    }

    private async Task<T> GetOrLoadAsync<T>(
        string domain,
        string cacheId,
        TimeSpan freshFor,
        TimeSpan staleFor,
        Func<CancellationToken, Task<T>> loader,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = DateTimeOffset.UtcNow;
        CacheEnvelope<T>? stale = null;
        if (memoryCache.TryGetValue(cacheId, out CacheEnvelope<T>? local) && local is not null)
        {
            if (local.FreshUntilUtc > now)
            {
                return local.Value;
            }

            if (local.StaleUntilUtc > now)
            {
                stale = local;
            }
        }

        try
        {
            var distributed = await sharedCache.GetAsync<CacheEnvelope<T>>(
                domain, cacheId, cancellationToken).ConfigureAwait(false);
            if (distributed is not null)
            {
                memoryCache.Set(cacheId, distributed, distributed.StaleUntilUtc);
                if (distributed.FreshUntilUtc > now)
                {
                    return distributed.Value;
                }

                if (distributed.StaleUntilUtc > now)
                {
                    stale = distributed;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // NOTE: Redis is a non-authoritative cache; cache unavailability must not block a healthy API query.
            logger.LogWarning(exception, "读取大屏 Redis 缓存失败，继续请求 API；Domain={CacheDomain}", domain);
        }

        try
        {
            var value = await loader(cancellationToken).ConfigureAwait(false);
            var timestamp = DateTimeOffset.UtcNow;
            var envelope = new CacheEnvelope<T>(
                value, timestamp.Add(freshFor), timestamp.Add(staleFor));
            memoryCache.Set(cacheId, envelope, envelope.StaleUntilUtc);
            try
            {
                await sharedCache.SetAsync(domain, cacheId, envelope, staleFor, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // NOTE: 数据 API 成功时，Redis 写入失败只能降低命中率，不能改变查询结果。
                logger.LogWarning(exception, "写入大屏 Redis 缓存失败；Domain={CacheDomain}", domain);
            }

            return value;
        }
        catch (TrafficApiException exception) when (
            stale is not null &&
            stale.StaleUntilUtc > DateTimeOffset.UtcNow &&
            IsDegradableFailure(exception))
        {
            logger.LogWarning(
                "大屏 API 暂时不可用，返回仍在 stale TTL 内的缓存；Domain={CacheDomain} HttpStatus={HttpStatus}",
                domain,
                exception.HttpStatusCode);
            return stale.Value;
        }
    }

    private static bool IsDegradableFailure(TrafficApiException exception) =>
        exception.HttpStatusCode is null or 500 or 502 or 503 or 504;

    private static void ValidateScope(string cacheScope)
    {
        if (string.IsNullOrWhiteSpace(cacheScope) || cacheScope.Length > 256)
        {
            throw new ArgumentException("必须提供当前用户权限范围指纹作为大屏缓存隔离键。", nameof(cacheScope));
        }
    }

    private static string CreateCacheId(params string?[] fields)
    {
        var canonical = string.Join("\u001f", fields.Select(value => value ?? "<null>"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }

    private sealed record CacheEnvelope<T>(
        T Value,
        DateTimeOffset FreshUntilUtc,
        DateTimeOffset StaleUntilUtc);
}
