using CarMonit.Application.Abstractions;
using CarMonit.Application.Configuration;
using CarMonit.Domain.Warnings;
using Microsoft.Extensions.Logging;

namespace CarMonit.Infrastructure.Configuration;

/// <summary>实现预警规则查询、事务式保存/删除和 Java Redis 预警订阅投影重建。</summary>
/// <param name="repository">MySQL 规则仓储。</param>
/// <param name="cache">写入 Java API 使用的 car_warning_rule:* Redis 键。</param>
/// <param name="logger">缓存刷新诊断日志。</param>
public sealed class CarWarningRuleService(
    ICarWarningRuleRepository repository,
    ICarWarningRuleCache cache,
    ILogger<CarWarningRuleService> logger) : ICarWarningRuleService
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<CarWarningRule>> QueryAsync(
        CarWarningRuleQuery query, CancellationToken cancellationToken = default) =>
        repository.QueryAsync(query, cancellationToken);

    /// <inheritdoc/>
    public Task<(IReadOnlyList<CarWarningRule> Rows, long Total)> QueryPageAsync(
        CarWarningRuleQuery query, int pageNum, int pageSize, CancellationToken cancellationToken = default) =>
        repository.QueryPageAsync(query, Math.Max(1, pageNum), Math.Clamp(pageSize, 1, 200), cancellationToken);

    /// <inheritdoc/>
    public Task<CarWarningRule?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
        repository.FindByIdAsync(id, cancellationToken);

    /// <inheritdoc/>
    public async Task<string> SaveAsync(
        CarWarningRule item, long userId, long? epsId, long? tenantId,
        CancellationToken cancellationToken = default)
    {
        Validate(item, userId);
        var id = await repository.SaveAsync(item, userId, epsId, tenantId, cancellationToken).ConfigureAwait(false);
        await RefreshCacheAfterCommitAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var normalized = ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim()).Distinct(StringComparer.Ordinal).ToArray();
        if (normalized.Length == 0) return 0;
        if (normalized.Length > 500) throw new ArgumentOutOfRangeException(nameof(ids), "单次最多删除 500 条预警规则。");
        var count = await repository.SoftDeleteAsync(normalized, cancellationToken).ConfigureAwait(false);
        if (count > 0) await RefreshCacheAfterCommitAsync(cancellationToken).ConfigureAwait(false);
        return count;
    }

    private async Task RefreshCacheAfterCommitAsync(CancellationToken cancellationToken)
    {
        try
        {
            var rules = await repository.QueryAsync(new CarWarningRuleQuery(), cancellationToken).ConfigureAwait(false);
            var projection = CarWarningRuleCacheProjection.Build(rules);
            await cache.ReplaceAsync(projection, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // DB commit already succeeded. Do not report the write as rolled back; preserve the failure for operations.
            logger.LogError(exception, "预警规则数据库已提交，但 car_warning_rule:* Redis 投影刷新失败。");
        }
    }

    private static void Validate(CarWarningRule item, long userId)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        if (item.Id?.Length > 50) throw new ArgumentException("规则 ID 不能超过 50 个字符。", nameof(item.Id));
        if (item.RuleName?.Length > 100) throw new ArgumentException("规则名称不能超过 100 个字符。", nameof(item.RuleName));
        if (item.Notice?.Length > 500) throw new ArgumentException("通知内容不能超过 500 个字符。", nameof(item.Notice));
        if (item.NoticeType?.Length > 10) throw new ArgumentException("通知方式编码不能超过 10 个字符。", nameof(item.NoticeType));
        if (item.BackCol1?.Length > 100 || item.BackCol2?.Length > 100)
            throw new ArgumentException("规则备用字段不能超过 100 个字符。");
        if (item.Remark?.Length > 500) throw new ArgumentException("规则备注不能超过 500 个字符。", nameof(item.Remark));
    }
}
