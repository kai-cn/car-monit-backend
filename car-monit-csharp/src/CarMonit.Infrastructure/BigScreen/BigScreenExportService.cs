/*
 * @description 编排 car-monit-api 异步导出任务的提交、Redis 元数据、状态、重试和安全下载。
 * @author GPT-6
 * @date 2026-11-30
 */
using CarMonit.Application.Abstractions;
using CarMonit.Application.Traffic;
using CarMonit.Domain.Monitoring;
using CarMonit.Infrastructure.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CarMonit.Infrastructure.BigScreen;

/// <summary>API-first 大屏导出任务服务；Redis 仅存小型任务元数据，不存导出文件或事实行。</summary>
/// <param name="queryService">car-monit-api HTTP 查询和导出客户端编排服务。</param>
/// <param name="cache">共享 Redis JSON 元数据缓存。</param>
/// <param name="limiter">跨实例提交/重试/下载限流器。</param>
/// <param name="downloadTokens">用户绑定 HMAC 下载票据服务。</param>
/// <param name="switches">V3 导出全局/灰度开关。</param>
/// <param name="options">任务留存及限流参数。</param>
/// <param name="logger">任务元数据保存/状态更新告警日志。</param>
public sealed class BigScreenExportService(
    TrafficDataQueryService queryService,
    ISharedJsonCache cache,
    IExportRateLimiter limiter,
    ExportDownloadTokenService downloadTokens,
    IFeatureSwitchService switches,
    IOptions<ExportOrchestrationOptions> options,
    ILogger<BigScreenExportService> logger) : IBigScreenExportService
{
    private readonly ExportOrchestrationOptions _options = options.Value;

    /// <inheritdoc/>
    public Task<BigScreenExportTaskMetadata> SubmitDisplayAsync(
        TrafficExportRequest request, BigScreenExportCaller caller,
        CancellationToken cancellationToken = default) =>
        SubmitAsync(request with { Mode = "display" }, caller, "submit", cancellationToken);

    /// <inheritdoc/>
    public async Task<BigScreenExportTaskMetadata> SubmitFullAsync(
        TrafficExportRequest request, BigScreenExportCaller caller,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(caller);
        // NOTE: Full is deliberately fail-closed until approval workflow and complete data-scope resolver are migrated.
        if (!caller.IsAdmin)
            throw new UnauthorizedAccessException("全字段导出暂不可用：审批工作流与组织数据范围尚未完成迁移。");
        return await SubmitAsync(request with { Mode = "full" }, caller, "submit", cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<(BigScreenExportTaskMetadata Metadata, TrafficExportTaskStatus Status)> GetStatusAsync(
        string taskId, BigScreenExportCaller caller, CancellationToken cancellationToken = default)
    {
        var metadata = await RequireOwnedTaskAsync(taskId, caller, cancellationToken).ConfigureAwait(false);
        var status = await queryService.GetExportStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
        var updated = metadata with
        {
            Status = status.Status,
            UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        await SaveMetadataAsync(updated, cancellationToken).ConfigureAwait(false);
        return (updated, status);
    }

    /// <inheritdoc/>
    public async Task<BigScreenExportTaskMetadata> RetryAsync(
        string taskId, BigScreenExportCaller caller, bool resume,
        CancellationToken cancellationToken = default)
    {
        var metadata = await RequireOwnedTaskAsync(taskId, caller, cancellationToken).ConfigureAwait(false);
        if (!await switches.IsEnabledAsync(FeatureSwitchService.ExportV3, caller.TenantId, cancellationToken)
                .ConfigureAwait(false))
            throw new InvalidOperationException("V3 导出已通过开关关闭。");
        if (metadata.Mode != "display")
            throw new UnauthorizedAccessException("全字段导出重试必须重新审批；当前审批工作流尚未迁移。");

        var status = await queryService.GetExportStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
        var normalized = status.Status.Trim().ToLowerInvariant();
        if (normalized is not ("failed" or "paused" or "canceled" or "cancelled"))
            throw new ArgumentException($"仅 failed/canceled/paused 任务可重试，当前状态为 {status.Status}。");

        await AcquireRateLimitAsync(caller.UserId, "retry", _options.RetryLimitPerHour,
            TimeSpan.FromHours(1), cancellationToken).ConfigureAwait(false);

        EnsureCurrentScopeMatches(metadata, caller);
        var request = RebuildRequest(metadata);
        var submitted = await queryService.SubmitExportAsync(request, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var replacement = new BigScreenExportTaskMetadata
        {
            TaskId = submitted.TaskId,
            UserId = caller.UserId,
            UserName = caller.UserName,
            TenantId = caller.TenantId,
            DepartmentId = caller.DepartmentId,
            OrgCode = metadata.OrgCode,
            Type = metadata.Type,
            Mode = metadata.Mode,
            StartTime = metadata.StartTime,
            EndTime = metadata.EndTime,
            Purpose = metadata.Purpose,
            Fields = metadata.Fields,
            FuzzyFields = metadata.FuzzyFields,
            Status = "submitted",
            Attempts = metadata.Attempts + 1,
            SubmittedAt = now,
            UpdatedAt = now,
            ResubmittedFrom = metadata.TaskId,
            ResumeMode = resume ? "resubmit" : "retry"
        };
        await SaveMetadataAsync(replacement, cancellationToken).ConfigureAwait(false);
        return replacement;
    }

    /// <inheritdoc/>
    public async Task<BigScreenExportDownloadInfo> CreateDownloadInfoAsync(
        string taskId, BigScreenExportCaller caller, CancellationToken cancellationToken = default)
    {
        var metadata = await RequireOwnedTaskAsync(taskId, caller, cancellationToken).ConfigureAwait(false);
        var status = await queryService.GetExportStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(status.Status, "done", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("导出任务尚未完成，不能签发下载令牌。");

        await AcquireRateLimitAsync(caller.UserId, "download-url", _options.DownloadLimitPerMinute,
            TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
        var token = downloadTokens.Sign(taskId, caller.UserId);
        return new BigScreenExportDownloadInfo(
            $"/manager/bigScreen/export/download/{Uri.EscapeDataString(taskId)}",
            token,
            ExportDownloadTokenService.TokenHeaderName,
            downloadTokens.TokenTtlSeconds);
    }

    /// <inheritdoc/>
    public async Task<TrafficExportDownload> DownloadAsync(
        string taskId, string downloadToken, BigScreenExportCaller caller,
        CancellationToken cancellationToken = default)
    {
        var metadata = await RequireOwnedTaskAsync(taskId, caller, cancellationToken).ConfigureAwait(false);
        if (!downloadTokens.Verify(downloadToken, taskId, caller.UserId))
            throw new UnauthorizedAccessException("下载令牌无效、已过期或与当前用户不匹配。");
        if (!string.Equals(metadata.Status, "done", StringComparison.OrdinalIgnoreCase))
        {
            // NOTE: 状态元数据可能比 API 慢一轮；再实时核对 API，防止伪造已完成状态。
            var status = await queryService.GetExportStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(status.Status, "done", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("导出任务尚未完成，不能下载。");
        }

        await AcquireRateLimitAsync(caller.UserId, "download", _options.DownloadLimitPerMinute,
            TimeSpan.FromMinutes(1), cancellationToken).ConfigureAwait(false);
        return await queryService.DownloadExportAsync(taskId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BigScreenExportTaskMetadata> SubmitAsync(
        TrafficExportRequest request, BigScreenExportCaller caller, string rateAction,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(caller);
        if (!await switches.IsEnabledAsync(FeatureSwitchService.ExportV3, caller.TenantId, cancellationToken)
                .ConfigureAwait(false))
            throw new InvalidOperationException("V3 异步导出已通过运行期开关关闭。");

        if (caller.UserId.Length == 0)
            throw new UnauthorizedAccessException("无法识别导出请求用户。");
        if (!caller.IsAdmin)
        {
            if (string.IsNullOrWhiteSpace(caller.OrgCode) ||
                !request.FuzzyFields.TryGetValue("orgcode", out var requestedOrg) ||
                !string.Equals(requestedOrg, caller.OrgCode, StringComparison.Ordinal))
                throw new UnauthorizedAccessException("非管理员导出必须限定在当前登录用户已验证的机构编码范围内。");
        }

        if (request.Fields.Count > 100 || request.FuzzyFields.Count > 32 ||
            request.FuzzyFields.Any(pair => pair.Key.Length > 64 || pair.Value.Length > 128) ||
            (request.Purpose?.Length ?? 0) > 500)
            throw new ArgumentOutOfRangeException(nameof(request), "导出字段、筛选值或用途说明超过允许容量。");

        await AcquireRateLimitAsync(caller.UserId, rateAction, _options.SubmitLimitPerHour,
            TimeSpan.FromHours(1), cancellationToken).ConfigureAwait(false);
        var submitted = await queryService.SubmitExportAsync(request, cancellationToken).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var metadata = new BigScreenExportTaskMetadata
        {
            TaskId = submitted.TaskId,
            UserId = caller.UserId,
            UserName = caller.UserName,
            TenantId = caller.TenantId,
            DepartmentId = caller.DepartmentId,
            OrgCode = caller.OrgCode,
            Type = ToApiTable(request.Table),
            Mode = "display",
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Purpose = request.Purpose,
            Fields = request.Fields,
            FuzzyFields = request.FuzzyFields,
            Status = "submitted",
            Attempts = 1,
            SubmittedAt = now,
            UpdatedAt = now
        };

        try
        {
            await SaveMetadataAsync(metadata, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // NOTE: API 已接受任务但本地 Redis 无法保存归属信息时，不能返回一个无 owner 保护的可下载 taskId。
            logger.LogCritical(exception,
                "API 已接受导出任务但 backend 无法保存任务归属元数据；TaskId={TaskId}",
                submitted.TaskId);
            throw new InvalidOperationException(
                "car-monit-api 已创建导出任务，但 backend 任务元数据保存失败；该任务不会向客户端开放下载。请由管理员核查 API 任务。",
                exception);
        }

        return metadata;
    }

    private async Task<BigScreenExportTaskMetadata> RequireOwnedTaskAsync(
        string taskId, BigScreenExportCaller caller, CancellationToken cancellationToken)
    {
        ValidateTaskId(taskId);
        var value = await cache.GetAsync<BigScreenExportTaskMetadata>(
            "export", "task_" + taskId, cancellationToken).ConfigureAwait(false);
        if (value is null)
            throw new KeyNotFoundException("导出任务不存在或已超过 7 天保留期限。");
        if (!string.Equals(value.UserId, caller.UserId, StringComparison.Ordinal) &&
            !caller.IsAdmin)
            throw new UnauthorizedAccessException("无权访问其他用户创建的导出任务。");
        return value;
    }

    private async Task SaveMetadataAsync(
        BigScreenExportTaskMetadata metadata, CancellationToken cancellationToken)
    {
        if (metadata.FuzzyFields.Count > 32 || metadata.Fields.Count > 100)
            throw new ArgumentOutOfRangeException(nameof(metadata), "导出任务元数据超过字段上限。");
        await cache.SetAsync(
            "export", "task_" + metadata.TaskId, metadata,
            TimeSpan.FromDays(Math.Clamp(_options.RetentionDays, 1, 30)),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task AcquireRateLimitAsync(
        string userId, string action, int limit, TimeSpan window, CancellationToken cancellationToken)
    {
        var allowed = await limiter.TryAcquireAsync($"{userId}:{action}", limit, window, cancellationToken)
            .ConfigureAwait(false);
        if (!allowed)
            throw new InvalidOperationException($"导出操作过于频繁，{action} 请求已达到限额。");
    }

    private void EnsureCurrentScopeMatches(BigScreenExportTaskMetadata metadata, BigScreenExportCaller caller)
    {
        if (caller.IsAdmin) return;
        if (!string.Equals(metadata.OrgCode, caller.OrgCode, StringComparison.Ordinal) ||
            !string.Equals(metadata.DepartmentId, caller.DepartmentId, StringComparison.Ordinal) ||
            !string.Equals(metadata.TenantId, caller.TenantId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("当前用户的组织/租户范围与原始导出任务不一致，拒绝重试。");
        if (!metadata.FuzzyFields.TryGetValue("orgcode", out var savedOrg) ||
            !string.Equals(savedOrg, caller.OrgCode, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("历史任务没有可验证的机构范围，拒绝重试。");
    }

    private static TrafficExportRequest RebuildRequest(BigScreenExportTaskMetadata metadata) => new()
    {
        Table = FromApiTable(metadata.Type),
        StartTime = metadata.StartTime,
        EndTime = metadata.EndTime,
        Mode = metadata.Mode,
        Purpose = metadata.Purpose,
        Fields = metadata.Fields,
        FuzzyFields = metadata.FuzzyFields
    };

    private static string ToApiTable(TrafficDataTable table) => table switch
    {
        TrafficDataTable.Snapshot => "snapshot",
        TrafficDataTable.Fee => "fee",
        TrafficDataTable.Trail => "trail",
        _ => throw new ArgumentOutOfRangeException(nameof(table))
    };

    private static TrafficDataTable FromApiTable(string type) => type switch
    {
        "snapshot" => TrafficDataTable.Snapshot,
        "fee" => TrafficDataTable.Fee,
        "trail" => TrafficDataTable.Trail,
        _ => throw new ArgumentException("导出元数据包含未知表类型。", nameof(type))
    };

    private static void ValidateTaskId(string taskId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || taskId.Length > 128 ||
            taskId.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_')))
            throw new ArgumentException("导出任务 ID 格式无效。", nameof(taskId));
    }
}
