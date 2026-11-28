/*
 * @description 在 Spring Security/审批工作流迁移完成前拒绝所有全字段导出。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>安全默认策略：当前没有可验证身份与审批数据，因此默认拒绝 full export。</summary>
public sealed class DenyUnapprovedFullExportPolicy : IFullExportApprovalPolicy
{
    /// <inheritdoc/>
    public Task EnsureApprovedAsync(
        TrafficExportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        throw new UnauthorizedAccessException(
            "全字段导出暂不可用：需先完成后台认证、数据权限和导出审批迁移。");
    }
}
