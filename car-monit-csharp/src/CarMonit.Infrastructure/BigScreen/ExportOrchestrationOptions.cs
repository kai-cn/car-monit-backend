/*
 * @description 配置大屏异步导出任务留存、用户限流和下载 HMAC 签名策略。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Infrastructure.BigScreen;

/// <summary>导出编排与安全下载配置。</summary>
public sealed class ExportOrchestrationOptions
{
    /// <summary>配置节名称。</summary>
    public const string SectionName = "ExportOrchestration";
    /// <summary>导出任务元数据在 Redis 保留天数。</summary>
    public int RetentionDays { get; set; } = 7;
    /// <summary>每个用户每小时最多提交次数。</summary>
    public int SubmitLimitPerHour { get; set; } = 10;
    /// <summary>每个用户每小时最多重试次数。</summary>
    public int RetryLimitPerHour { get; set; } = 10;
    /// <summary>每个用户每分钟最多下载次数。</summary>
    public int DownloadLimitPerMinute { get; set; } = 6;
    /// <summary>下载 HMAC 密钥；必须由 EXPORT_DOWNLOAD_SECRET 环境变量注入且至少 32 UTF-8 字节。</summary>
    public string SigningSecret { get; set; } = "";
    /// <summary>下载签名有效秒数；最大 15 分钟。</summary>
    public int DownloadTokenTtlSeconds { get; set; } = 900;
}
