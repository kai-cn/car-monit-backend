/*
 * @description 迁移 Java FeatureSwitchService 的 Redis 全局覆盖、租户百分比灰度和默认值回退。
 * @author GPT-6
 * @date 2026-11-30
 * @dependencies StackExchange.Redis
 */
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using CarMonit.Application.Abstractions;
using CarMonit.Infrastructure.Redis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CarMonit.Infrastructure.BigScreen;

/// <summary>大屏功能开关服务；Redis 不可用时按 Java 规则回退到配置默认值。</summary>
/// <param name="multiplexer">Redis 连接；本地禁用 Redis 时为 null。</param>
/// <param name="redisOptions">环境名、KeyPrefix 与逻辑库。</param>
/// <param name="defaults">appsettings 的开关默认值。</param>
/// <param name="logger">Redis 访问错误日志记录器。</param>
public sealed class FeatureSwitchService(
    IConnectionMultiplexer? multiplexer,
    IOptions<RedisSharingOptions> redisOptions,
    IOptions<BigScreenSwitchOptions> defaults,
    ILogger<FeatureSwitchService> logger) : IFeatureSwitchService
{
    /// <summary>大屏统计优先访问 car-monit-api 的开关名。</summary>
    public const string StatsApiFirst = "stats-api-first";
    /// <summary>实时预警优先调用 API ES 查询的开关名。</summary>
    public const string WarningApi = "warning-api";
    /// <summary>启用 Redis/GaussDB 位置索引的开关名。</summary>
    public const string LocationIndex = "location-index";
    /// <summary>使用 API V3 异步导出的开关名。</summary>
    public const string ExportV3 = "export-v3";
    /// <summary>启用跨服务字典版本协同的开关名。</summary>
    public const string DictVersion = "dict-version";
    /// <summary>优先通过 API 查询车辆轨迹的开关名。</summary>
    public const string TrailApi = "trail-api";
    /// <summary>允许全字段导出审批流程生效的安全开关名。</summary>
    public const string ExportApproval = "export-approval";
    /// <summary>将 API 轨迹点物化到 backend 本地表的开关名。</summary>
    public const string TrailMaterialize = "trail-materialize";

    private static readonly string[] Names =
    [
        StatsApiFirst, WarningApi, LocationIndex, ExportV3,
        DictVersion, TrailApi, ExportApproval, TrailMaterialize
    ];
    private static readonly TimeSpan LocalCacheTtl = TimeSpan.FromSeconds(10);
    private readonly ConcurrentDictionary<string, CachedValue> _local = new(StringComparer.Ordinal);
    private readonly IDatabase? _database = multiplexer?.GetDatabase(redisOptions.Value.Database);
    private readonly RedisSharingOptions _redis = redisOptions.Value;
    private readonly BigScreenSwitchOptions _defaults = defaults.Value;

    /// <inheritdoc/>
    public async Task<bool> IsEnabledAsync(
        string name, string? tenantId, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        var cacheKey = name + "|" + (tenantId ?? "");
        var now = DateTimeOffset.UtcNow;
        if (_local.TryGetValue(cacheKey, out var cached) && cached.ExpiresAtUtc > now)
            return cached.Value;

        var value = await ResolveAsync(name, tenantId, cancellationToken).ConfigureAwait(false);
        _local[cacheKey] = new CachedValue(value, now.Add(LocalCacheTtl));
        return value;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, bool>> GetSnapshotAsync(
        string? tenantId, CancellationToken cancellationToken = default)
    {
        var result = new SortedDictionary<string, bool>(StringComparer.Ordinal);
        foreach (var name in Names)
            result[name] = await IsEnabledAsync(name, tenantId, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, bool> GetDefaults()
    {
        var result = new SortedDictionary<string, bool>(StringComparer.Ordinal);
        foreach (var name in Names) result[name] = DefaultValue(name);
        return result;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, FeatureSwitchGrayRule>> GetGraySnapshotAsync(
        CancellationToken cancellationToken = default)
    {
        var result = new SortedDictionary<string, FeatureSwitchGrayRule>(StringComparer.Ordinal);
        foreach (var name in Names)
        {
            var percent = await ReadStringAsync(GrayPercentKey(name), cancellationToken).ConfigureAwait(false);
            var tenants = await ReadStringAsync(GrayTenantsKey(name), cancellationToken).ConfigureAwait(false);
            if (percent is null && tenants is null) continue;
            result[name] = new FeatureSwitchGrayRule(
                percent is null ? 100 : ParsePercent(percent),
                SplitTenants(tenants));
        }
        return result;
    }

    /// <inheritdoc/>
    public async Task OverrideAsync(string name, bool enabled, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        EnsureRedisAvailable();
        await WriteStringAsync(SwitchKey(name), enabled ? "on" : "off", cancellationToken).ConfigureAwait(false);
        ClearLocal(name);
    }

    /// <inheritdoc/>
    public async Task ClearOverrideAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        EnsureRedisAvailable();
        await DeleteKeyAsync(SwitchKey(name), cancellationToken).ConfigureAwait(false);
        ClearLocal(name);
    }

    /// <inheritdoc/>
    public async Task OverrideGrayAsync(
        string name, int percent, string? tenantsCsv, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        EnsureRedisAvailable();
        var safePercent = Math.Clamp(percent, 0, 100);
        await WriteStringAsync(GrayPercentKey(name),
            safePercent.ToString(System.Globalization.CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(tenantsCsv))
        {
            await DeleteKeyAsync(GrayTenantsKey(name), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            var tenants = SplitTenants(tenantsCsv);
            if (tenants.Count > 1000 || tenants.Any(value => value.Length > 128))
                throw new ArgumentOutOfRangeException(nameof(tenantsCsv), "租户白名单最多 1000 个，每个 ID 最多 128 字符。");
            await WriteStringAsync(GrayTenantsKey(name), string.Join(',', tenants), cancellationToken).ConfigureAwait(false);
        }
        ClearLocal(name);
    }

    /// <inheritdoc/>
    public async Task ClearGrayAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        EnsureRedisAvailable();
        await DeleteKeyAsync(GrayPercentKey(name), cancellationToken).ConfigureAwait(false);
        await DeleteKeyAsync(GrayTenantsKey(name), cancellationToken).ConfigureAwait(false);
        ClearLocal(name);
    }

    private async Task<bool> ResolveAsync(string name, string? tenantId, CancellationToken cancellationToken)
    {
        var global = await ReadStringAsync(SwitchKey(name), cancellationToken).ConfigureAwait(false);
        if (global is not null) return IsTruthy(global);

        var percentValue = await ReadStringAsync(GrayPercentKey(name), cancellationToken).ConfigureAwait(false);
        var tenantValue = await ReadStringAsync(GrayTenantsKey(name), cancellationToken).ConfigureAwait(false);
        if (percentValue is not null || tenantValue is not null)
        {
            var tenants = SplitTenants(tenantValue);
            if (tenants.Count > 0)
                return tenantId is not null && tenants.Contains(tenantId, StringComparer.Ordinal);
            var percent = percentValue is null ? 100 : ParsePercent(percentValue);
            if (percent <= 0) return false;
            if (percent >= 100) return true;
            return GetBucket(name, tenantId) < percent;
        }

        return DefaultValue(name);
    }

    private async Task<string?> ReadStringAsync(string key, CancellationToken cancellationToken)
    {
        if (_database is null) return null;
        try
        {
            var value = await _database.StringGetAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
            return value.IsNull ? null : value.ToString();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RedisException exception)
        {
            // NOTE: Redis 是非权威配置覆盖层；读取故障时回退 appsettings 默认值。
            logger.LogWarning(exception, "读取大屏灰度开关 Redis 键失败；Key={Key}", key);
            return null;
        }
    }

    private async Task WriteStringAsync(string key, string value, CancellationToken cancellationToken)
    {
        try
        {
            await _database!.StringSetAsync(key, value).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RedisException exception)
        {
            throw new InvalidOperationException("写入大屏运行期开关失败，未确认覆盖已生效。", exception);
        }
    }

    private async Task DeleteKeyAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await _database!.KeyDeleteAsync(key).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RedisException exception)
        {
            throw new InvalidOperationException("删除大屏运行期开关失败，未确认回滚已生效。", exception);
        }
    }

    private bool DefaultValue(string name) => name switch
    {
        StatsApiFirst => _defaults.StatsApiFirst,
        WarningApi => _defaults.WarningApi,
        LocationIndex => _defaults.LocationIndex,
        ExportV3 => _defaults.ExportV3,
        DictVersion => _defaults.DictVersion,
        TrailApi => _defaults.TrailApi,
        ExportApproval => _defaults.ExportApproval,
        TrailMaterialize => _defaults.TrailMaterialize,
        _ => throw new ArgumentException("未知的大屏开关名称。", nameof(name))
    };

    private string SwitchKey(string name) => $"{_redis.KeyPrefix}:{_redis.Environment}:switch:{name}";
    private string GrayPercentKey(string name) => $"{_redis.KeyPrefix}:{_redis.Environment}:gray:{name}:percent";
    private string GrayTenantsKey(string name) => $"{_redis.KeyPrefix}:{_redis.Environment}:gray:{name}:tenants";

    private void EnsureRedisAvailable()
    {
        if (_database is null)
            throw new InvalidOperationException("Redis 未启用；运行期大屏开关不能写入持久覆盖。");
    }

    private void ClearLocal(string name)
    {
        foreach (var key in _local.Keys.Where(key => key.StartsWith(name + "|", StringComparison.Ordinal)))
            _local.TryRemove(key, out _);
    }

    private static void ValidateName(string name)
    {
        if (!Names.Contains(name, StringComparer.Ordinal))
            throw new ArgumentException("未知的大屏功能开关名称。", nameof(name));
    }

    private static bool IsTruthy(string text) =>
        text.Equals("on", StringComparison.OrdinalIgnoreCase) ||
        text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1";

    private static int ParsePercent(string value) =>
        int.TryParse(value, out var number) ? Math.Clamp(number, 0, 100) : 100;

    private static List<string> SplitTenants(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal).ToList();

    private static int GetBucket(string name, string? tenantId)
    {
        var key = name + "|" + (tenantId ?? "anonymous");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var raw = BinaryPrimitives.ReadInt64BigEndian(hash) & long.MaxValue;
        return (int)(raw % 100);
    }

    private sealed record CachedValue(bool Value, DateTimeOffset ExpiresAtUtc);
}
