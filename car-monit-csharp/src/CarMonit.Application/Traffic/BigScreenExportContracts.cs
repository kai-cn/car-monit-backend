/*
 * @description 定义大屏导出任务元数据、当前用户范围和下载签名信息的应用契约。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Application.Traffic;

/// <summary>已认证的导出请求主体及当前数据范围。</summary>
public sealed record BigScreenExportCaller(
    string UserId,
    string UserName,
    string? TenantId,
    string? DepartmentId,
    string? OrgCode,
    bool IsAdmin);

/// <summary>Redis 轻量保存的导出任务元数据；不存储导出文件、导出行或完整响应体。</summary>
public sealed record BigScreenExportTaskMetadata
{
    /// <summary>API taskId。</summary>
    public required string TaskId { get; init; }
    /// <summary>提交用户 ID。</summary>
    public required string UserId { get; init; }
    /// <summary>提交用户名。</summary>
    public string? UserName { get; init; }
    /// <summary>提交主体租户 ID。</summary>
    public string? TenantId { get; init; }
    /// <summary>提交主体部门 ID。</summary>
    public string? DepartmentId { get; init; }
    /// <summary>非管理员任务冻结的组织编码范围。</summary>
    public string? OrgCode { get; init; }
    /// <summary>数据表类型 snapshot/fee/trail。</summary>
    public required string Type { get; init; }
    /// <summary>导出模式 display/full。</summary>
    public required string Mode { get; init; }
    /// <summary>开始时间。</summary>
    public required string StartTime { get; init; }
    /// <summary>结束时间。</summary>
    public required string EndTime { get; init; }
    /// <summary>导出用途说明。</summary>
    public string? Purpose { get; init; }
    /// <summary>展示字段白名单。</summary>
    public IReadOnlyList<string> Fields { get; init; } = Array.Empty<string>();
    /// <summary>已冻结的筛选条件。</summary>
    public IReadOnlyDictionary<string, string> FuzzyFields { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
    /// <summary>当前 API 状态。</summary>
    public string Status { get; init; } = "submitted";
    /// <summary>历史提交次数，包括初次提交。</summary>
    public int Attempts { get; init; } = 1;
    /// <summary>最近一次提交时间 Unix 毫秒值。</summary>
    public long SubmittedAt { get; init; }
    /// <summary>最近一次状态更新时间 Unix 毫秒值。</summary>
    public long UpdatedAt { get; init; }
    /// <summary>上一次重试/恢复所对应的旧 taskId。</summary>
    public string? ResubmittedFrom { get; init; }
    /// <summary>恢复方式：resubmit/retry。</summary>
    public string? ResumeMode { get; init; }
}

/// <summary>创建下载 URL 后通过 X-Export-Download-Token 请求头传输的短时票据。</summary>
public sealed record BigScreenExportDownloadInfo(
    string Url,
    string DownloadToken,
    string TokenHeader,
    int ExpiresInSeconds);
