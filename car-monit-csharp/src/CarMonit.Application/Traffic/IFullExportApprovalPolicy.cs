/*
 * @description 为全字段大表导出设置独立审批门禁，防止普通查询权限触发重型数据扫描。
 * @author GPT-6
 * @date 2026-11-29 03:48:23
 */

namespace CarMonit.Application.Traffic;

/// <summary>校验全字段导出是否已由服务端审批。</summary>
public interface IFullExportApprovalPolicy
{
    /// <summary>验证调用主体是否有权提交全字段导出任务。</summary>
    /// <param name="request">完整导出请求。</param>
    /// <param name="cancellationToken">审批检查取消信号。</param>
    /// <returns>审批通过时正常完成；拒绝时以异常终止。</returns>
    /// <exception cref="UnauthorizedAccessException">调用主体尚无可验证的全字段导出审批记录时抛出。</exception>
    /// <remarks>审批必须从服务端用户身份、权限和审批单读取，不能信任 HTTP body 中的任意布尔字段。</remarks>
    Task EnsureApprovedAsync(
        TrafficExportRequest request,
        CancellationToken cancellationToken = default);
}
