/*
 * @description 定义大屏 API 优先、缓存/索引/导出灰度与回滚开关管理端口。
 * @author GPT-6
 * @date 2026-11-30
 */
namespace CarMonit.Application.Abstractions;

/// <summary>提供租户灰度判断及运行期 Redis 全局覆盖。</summary>
public interface IFeatureSwitchService
{
    /// <summary>按开关名与租户判断功能是否启用。</summary>
    /// <param name="name">受控开关名。</param>
    /// <param name="tenantId">当前认证主体租户 ID；为空时按 anonymous 计算灰度。</param>
    /// <param name="cancellationToken">Redis 读取取消信号。</param>
    Task<bool> IsEnabledAsync(string name, string? tenantId, CancellationToken cancellationToken = default);
    /// <summary>获取当前租户所有开关的生效状态。</summary>
    Task<IReadOnlyDictionary<string, bool>> GetSnapshotAsync(string? tenantId, CancellationToken cancellationToken = default);
    /// <summary>获取配置文件默认值，不含 Redis 运行期覆盖。</summary>
    IReadOnlyDictionary<string, bool> GetDefaults();
    /// <summary>获取所有存在灰度规则的开关的百分比和租户白名单。</summary>
    Task<IReadOnlyDictionary<string, FeatureSwitchGrayRule>> GetGraySnapshotAsync(CancellationToken cancellationToken = default);
    /// <summary>设置全局运行期开关覆盖，立即清除本进程本地缓存。</summary>
    Task OverrideAsync(string name, bool enabled, CancellationToken cancellationToken = default);
    /// <summary>删除全局运行期覆盖，回退灰度规则或配置默认值。</summary>
    Task ClearOverrideAsync(string name, CancellationToken cancellationToken = default);
    /// <summary>设置租户白名单/百分比灰度规则。</summary>
    Task OverrideGrayAsync(string name, int percent, string? tenantsCsv, CancellationToken cancellationToken = default);
    /// <summary>清除租户灰度覆盖。</summary>
    Task ClearGrayAsync(string name, CancellationToken cancellationToken = default);
}

/// <summary>一个开关的灰度配置快照。</summary>
public sealed record FeatureSwitchGrayRule(int Percent, IReadOnlyList<string> Tenants);
